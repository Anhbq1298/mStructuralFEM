using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Structural.Core.Numerics;

namespace Verification;

/// <summary>
/// Small shell model for element benchmarks, built apart from the building solver. A node whose elements all lie in one plane
/// has no stiffness about the normal, so that rotation is left out. Elsewhere all rotations stay.
/// </summary>
internal sealed class ShellModel(IReadOnlyList<V3> points, IReadOnlyList<int[]> quads, ShellQuad property)
{
    private readonly HashSet<int> held = [];
    public double[] Loads { get; } = new double[points.Count * 6];
    public IReadOnlyList<V3> Points => points;

    public static ShellModel Grid(int nx, int ny, Func<double, double, V3> shape, ShellQuad property)
    {
        var points = Enumerable.Range(0, ny + 1).SelectMany(j => Enumerable.Range(0, nx + 1).Select(i => shape((double)i / nx, (double)j / ny))).ToArray();
        int At(int i, int j) => j * (nx + 1) + i;
        var quads = Enumerable.Range(0, ny).SelectMany(j => Enumerable.Range(0, nx).Select(i => new[] { At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1) })).ToArray();
        return new(points, quads, property);
    }

    /// <summary>Holds global directions given as a list of 0 to 5.</summary>
    public ShellModel Hold(Func<V3, bool> where, params int[] directions)
    {
        for (int i = 0; i < points.Count; i++)
        {
            if (where(points[i])) foreach (int d in directions) held.Add(6 * i + d);
        }
        return this;
    }

    public int Node(V3 at) => Enumerable.Range(0, points.Count).MinBy(i => (points[i] - at).Length());

    public V3[] Corners(int[] quad) => [.. quad.Select(i => points[i])];

    /// <summary>Adds a force per area in a global direction.</summary>
    public ShellModel Press(V3 pressure)
    {
        foreach (var quad in quads)
        {
            var shares = Quad4Shell.Shares(Corners(quad));
            for (int i = 0; i < 4; i++)
            for (int d = 0; d < 3; d++) Loads[6 * quad[i] + d] += shares[i] * pressure[d];
        }
        return this;
    }

    public double[] Solve()
    {
        int n = points.Count;
        bool plate = property.Bending > 0;
        var normals = Enumerable.Range(0, n).Select(_ => new List<V3>()).ToArray();
        foreach (var quad in quads)
        {
            var normal = new QuadGeometryNormal(Corners(quad)).Value;
            foreach (int i in quad) normals[i].Add(normal);
        }
        // Columns: global DOF to a short list of unknowns.
        var rows = new List<(int Column, double Scale)>[6 * n];
        int size = 0;
        for (int i = 0; i < n; i++)
        {
            for (int d = 0; d < 6; d++) rows[6 * i + d] = [];
            for (int d = 0; d < 3; d++) if (!held.Contains(6 * i + d)) rows[6 * i + d].Add((size++, 1));
            if (!plate) continue;
            // Rotation axes that respect the held rotations and the missing drilling rotation.
            var blocked = new List<V3>();
            void Block(V3 axis)
            {
                foreach (var b in blocked) axis -= b * axis.Dot(b);
                if (axis.Length() > 1e-6) blocked.Add(axis.Unit());
            }
            for (int d = 0; d < 3; d++) if (held.Contains(6 * i + 3 + d)) Block(new(d == 0 ? 1 : 0, d == 1 ? 1 : 0, d == 2 ? 1 : 0));
            // A partly held normal leaves only directions that do have stiffness.
            if (!property.Drilling && normals[i].All(m => m.Cross(normals[i][0]).Length() < 1e-9) && blocked.All(b => Math.Abs(b.Dot(normals[i][0])) < 1e-9)) Block(normals[i][0]);
            foreach (var seed in new V3[] { new(1, 0, 0), new(0, 1, 0), new(0, 0, 1) })
            {
                var axis = seed;
                foreach (var b in blocked) axis -= b * axis.Dot(b);
                if (blocked.Count == 3 || axis.Length() < 0.1) continue;
                axis = axis.Unit();
                blocked.Add(axis);
                for (int d = 0; d < 3; d++) if (axis[d] != 0) rows[6 * i + 3 + d].Add((size, axis[d]));
                size++;
            }
        }
        var k = new Sparse(size);
        var element = new Quad4Shell();
        int width = plate ? 6 : 3;
        foreach (var quad in quads)
        {
            var matrix = element.Matrix(property, Corners(quad));
            int Dof(int i) => 6 * quad[i / width] + i % width;
            for (int i = 0; i < 4 * width; i++)
            for (int j = 0; j < 4 * width; j++)
            foreach (var a in rows[Dof(i)])
            foreach (var b in rows[Dof(j)])
            {
                if (a.Column >= b.Column) k.Add(a.Column, b.Column, a.Scale * matrix[i, j] * b.Scale);
            }
        }
        var f = new double[size];
        for (int d = 0; d < Loads.Length; d++) foreach (var (column, scale) in rows[d]) f[column] += scale * Loads[d];
        var x = k.Factorize().Solve(f);
        return [.. rows.Select(r => r.Sum(t => t.Scale * x[t.Column]))];
    }

    private readonly record struct QuadGeometryNormal(V3[] P)
    {
        public V3 Value => (P[2] - P[0]).Cross(P[3] - P[1]).Unit();
    }
}
