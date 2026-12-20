using Structural.Core.Domain;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

internal sealed class DiaphragmMap
{
    private readonly (int Index, double Scale)[][] rows;
    public int Size { get; }

    public DiaphragmMap(Building model, int[] equations, double[] inertia, CancellationToken token)
    {
        if (model.Input?.StabilizedDofs.Length > 0)
        {
            throw new InvalidDataException("MS1601 Cannot project a prepared diagonal correction.");
        }
        rows = new (int, double)[equations.Length][];
        int next = 0;
        var names = new HashSet<string>();
        foreach (var group in model.Diaphragms)
        {
            token.ThrowIfCancellationRequested();
            var ids = group.Nodes;
            if (string.IsNullOrWhiteSpace(group.Name) || !names.Add(group.Name) || ids.IsDefaultOrEmpty ||
                ids.Length < 2 || ids.Any(id => (uint)id >= model.Nodes.Length))
            {
                throw new InvalidDataException("MS1601 Invalid rigid diaphragm.");
            }
            V3 Pos(int id) => model.Nodes[id].Position;
            // The centre along X comes from the mass that moves along Y, and the other way round, so that the mass matrix stays diagonal.
            double Center(int axis)
            {
                double total = ids.Sum(id => inertia[6 * id + 1 - axis]);
                return total > 0 ? ids.Sum(id => Pos(id)[axis] * inertia[6 * id + 1 - axis]) / total : ids.Average(id => Pos(id)[axis]);
            }
            double x = Center(0), y = Center(1);
            if (ids.All(id => (Pos(id) - Pos(ids[0])).Length() <= 1e-10))
            {
                throw new InvalidDataException("MS1601 Coincident diaphragm joints.");
            }
            int ux = next++;
            int uy = next++;
            int rz = next++;
            foreach (int id in ids)
            {
                int d = id * 6;
                if (rows[d] != null || equations[d] < 0 || equations[d + 1] < 0 || equations[d + 5] < 0 ||
                    Math.Abs(Pos(id).Z - Pos(ids[0]).Z) > 1e-9)
                {
                    throw new InvalidDataException("MS1601 Conflicting or noncoplanar diaphragm.");
                }
                rows[d] = [(ux, 1), (rz, y - Pos(id).Y)];
                rows[d + 1] = [(uy, 1), (rz, Pos(id).X - x)];
                rows[d + 5] = [(rz, 1)];
            }
        }
        for (int d = 0; d < rows.Length; d++)
        {
            rows[d] ??= equations[d] < 0 ? [] : [(next++, 1)];
        }
        Size = next;
    }

    public void Assemble(Sparse k, int[] ids, double[,] local)
    {
        for (int i = 0; i < ids.Length; i++)
        for (int j = 0; j < ids.Length; j++)
        foreach (var a in rows[ids[i]])
        foreach (var b in rows[ids[j]])
        {
            if (a.Index >= b.Index) k.Add(a.Index, b.Index, a.Scale * local[i, j] * b.Scale);
        }
    }

    public double[] Expand(double[] reduced)
    {
        var full = new double[rows.Length];
        for (int d = 0; d < rows.Length; d++)
        foreach (var term in rows[d]) full[d] += term.Scale * reduced[term.Index];
        return full;
    }

    public double[] Project(double[] full)
    {
        var reduced = new double[Size];
        for (int d = 0; d < rows.Length; d++)
        foreach (var term in rows[d]) reduced[term.Index] += term.Scale * full[d];
        return reduced;
    }

    public (int, double)[] Drift(int[] ids, double[] values, double scale) =>
        ids.SelectMany((id, i) => rows[id].Select(t => (t.Index, scale * values[i] * t.Scale))).ToArray();

    public void Mass(Building model, double[] inertia, double[] diagonal, double[][] influence, double cx, double cy)
    {
        for (int d = 0; d < rows.Length; d++)
        {
            int axis = d % 6;
            if (rows[d].Length == 0) continue;
            int node = d / 6;
            foreach (var term in rows[d])
            {
                diagonal[term.Index] += inertia[d] * term.Scale * term.Scale;
            }
            if (axis == 5) influence[2][rows[d][0].Index] = 1;
            if (axis > 1) continue;
            int index = rows[d][0].Index;
            influence[axis][index] = 1;
            var point = model.Nodes[node].Position;
            double turn = axis == 0 ? cy - point.Y : point.X - cx;
            if (rows[d].Length == 2)
            {
                var rotation = rows[d][1];
                turn -= rotation.Scale;
                influence[2][rotation.Index] = 1;
            }
            influence[2][index] = turn;
        }
    }
}
