using Structural.Core.Domain;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Connects six degrees of freedom per node with the equations that are solved. It holds restraints and rigid floors.</summary>
internal sealed class DofMap
{
    private readonly int[] equations;
    private readonly DiaphragmMap? floors;

    private DofMap(int[] equations, DiaphragmMap? floors)
    {
        this.equations = equations;
        this.floors = floors;
        Size = floors?.Size ?? equations.Count(e => e >= 0);
    }

    /// <summary>Number of equations.</summary>
    public int Size { get; }

    /// <param name="equations">Equation of each degree of freedom, or -1.</param>
    /// <param name="inertia">Mass of each degree of freedom, which places the centre of each rigid floor.</param>
    public static DofMap Create(Building building, int[] equations, double[] inertia, CancellationToken token) =>
        new(equations, building.Diaphragms.IsDefaultOrEmpty ? null : new(building, equations, inertia, token));

    public static DofMap Create(int[] equations) => new(equations, null);

    /// <summary>Numbers the free degrees of freedom in node order.</summary>
    public static int[] Number(IEnumerable<int> restraints)
    {
        int free = 0;
        var numbers = new List<int>();
        foreach (int mask in restraints)
        {
            if (mask < 0 || mask > 63) throw new InvalidDataException("Invalid DOF mask.");
            for (int axis = 0; axis < 6; axis++) numbers.Add((mask & (1 << axis)) == 0 ? free++ : -1);
        }
        return [.. numbers];
    }

    public bool IsActive(int dof) => equations[dof] >= 0;
    public int Equation(int dof) => equations[dof];

    /// <summary>Equations in the order of the nodes. A supplied numbering can differ from it.</summary>
    public IEnumerable<int> NodeOrder() => floors != null ? Enumerable.Range(0, Size) : equations.Where(e => e >= 0);

    public void Assemble(Sparse k, int[] ids, double[,] element)
    {
        if (floors != null)
        {
            floors.Assemble(k, ids, element);
            return;
        }
        for (int i = 0; i < ids.Length; i++)
        for (int j = 0; j <= i; j++)
        {
            int r = equations[ids[i]], s = equations[ids[j]];
            if (r >= 0 && s >= 0) k.Add(r, s, element[i, j]);
        }
    }

    public double[] Expand(double[] reduced) => floors?.Expand(reduced) ?? [.. equations.Select(r => r < 0 ? 0 : reduced[r])];

    public double[] Project(double[] full)
    {
        if (floors != null) return floors.Project(full);
        var reduced = new double[Size];
        for (int i = 0; i < full.Length; i++)
        {
            if (equations[i] >= 0) reduced[equations[i]] = full[i];
        }
        return reduced;
    }

    /// <summary>One row of weighted displacements in terms of the equations.</summary>
    public (int, double)[] Row(int[] ids, double[] values, double scale) => floors?.Drift(ids, values, scale) ??
        [.. ids.Select((id, i) => (equations[id], values[i] * scale)).Where(x => x.Item1 >= 0)];

    /// <summary>Diagonal mass, and unit movements along X and Y and about Z through (cx, cy).</summary>
    public (double[] Diagonal, double[][] Influence) Mass(Building building, double[] inertia, double cx, double cy)
    {
        var diagonal = new double[Size];
        double[][] influence = [new double[Size], new double[Size], new double[Size]];
        if (floors != null)
        {
            floors.Mass(building, inertia, diagonal, influence, cx, cy);
            return (diagonal, influence);
        }
        for (int i = 0; i < equations.Length; i++)
        {
            int r = equations[i], d = i % 6, j = i / 6;
            if (r < 0) continue;
            diagonal[r] = inertia[i];
            if (d == 5) influence[2][r] = 1;
            if (d > 1) continue;
            var p = building.Nodes[j].Position;
            influence[d][r] = 1;
            influence[2][r] = d == 0 ? cy - p.Y : p.X - cx;
        }
        return (diagonal, influence);
    }
}
