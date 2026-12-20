using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Finds the frame elements and wall edges under a floor edge and hands them its load.</summary>
internal sealed class LineSupports
{
    private const double Tolerance = EdgeNet.Tolerance;
    private const double Cell = 0.01;
    private readonly IReadOnlyList<FloorNode> nodes;
    private readonly ILookup<long, Support> levels;

    public LineSupports(IReadOnlyList<FloorNode> nodes, IReadOnlyList<Frame> frames, IEnumerable<int[]> walls)
    {
        this.nodes = nodes;
        var beams = frames.Select((f, i) => (f, i)).Where(x => x.f.Behavior != FrameBehavior.Truss).Select(x => new Support(x.i, x.f.I, x.f.J));
        var edges = walls.SelectMany(w => w.Select((n, i) => (Math.Min(n, w[(i + 1) % w.Length]), Math.Max(n, w[(i + 1) % w.Length])))).Distinct()
            .Select(e => new Support(-1, e.Item1, e.Item2));
        levels = beams.Concat(edges).Where(s => Math.Abs(Z(s.I) - Z(s.J)) <= Tolerance).ToLookup(s => Level(Z(s.I)));
    }

    public bool Holds(V3 a, V3 b) => (b - a).Length() - Under(a, b).Sum(s => s.To - s.From) <= 2 * Tolerance;

    /// <summary>Returns the parts of the edge that nothing supports.</summary>
    /// <param name="force">Load of one metre of width on one metre of edge.</param>
    public IEnumerable<EdgeLoad> Put(EdgeLoad edge, V3 force, ICollection<FrameLoad> frames, ICollection<JointLoad> joints)
    {
        double at = edge.From;
        var axis = (edge.B - edge.A).Unit();
        foreach (var (from, to, support) in Under(edge.A, edge.B).OrderBy(s => s.From))
        {
            double low = Math.Max(from, edge.From), high = Math.Min(to, edge.To);
            if (high - low <= 1e-12) continue;
            if (low > at + 2 * Tolerance) yield return edge.Part(at, low);
            at = high;
            double i = (nodes[support.I].Position - edge.A).Dot(axis), j = (nodes[support.J].Position - edge.A).Dot(axis);
            double length = Math.Abs(j - i);
            double p = Math.Clamp(Math.Abs(low - i), 0, length), q = Math.Clamp(Math.Abs(high - i), 0, length);
            var (start, end) = (force * edge.At(low), force * edge.At(high));
            if (p > q) (p, q, start, end) = (q, p, end, start);
            if (support.Frame >= 0)
            {
                frames.Add(new(support.Frame, p, q, start, end));
                continue;
            }
            // A wall edge passes the load to its two nodes in proportion to the distance.
            var total = (start + end) * ((q - p) / 2);
            var second = (start * ((2 * p + q) / 6) + end * ((p + 2 * q) / 6)) * ((q - p) / length);
            var first = total - second;
            joints.Add(new(support.I, first.X, first.Y, first.Z));
            joints.Add(new(support.J, second.X, second.Y, second.Z));
        }
        if (edge.To > at + 2 * Tolerance) yield return edge.Part(at, edge.To);
    }

    // Beams come first. Walls fill what beams leave open.
    private List<(double From, double To, Support Support)> Under(V3 a, V3 b)
    {
        var axis = (b - a).Unit();
        double length = (b - a).Length();
        long level = Level(a.Z);
        var found = new List<(double From, double To, Support Support)>();
        foreach (var support in levels[level - 1].Concat(levels[level]).Concat(levels[level + 1]))
        {
            var (i, j) = (nodes[support.I].Position - a, nodes[support.J].Position - a);
            if ((i - axis * i.Dot(axis)).Length() > Tolerance || (j - axis * j.Dot(axis)).Length() > Tolerance) continue;
            double from = Math.Max(0, Math.Min(i.Dot(axis), j.Dot(axis))), to = Math.Min(length, Math.Max(i.Dot(axis), j.Dot(axis)));
            if (to - from > Tolerance) found.Add((from, to, support));
        }
        var beams = found.Where(f => f.Support.Frame >= 0).OrderBy(f => f.From).ToList();
        for (int n = 1; n < beams.Count; n++)
        {
            if (beams[n].From < beams[n - 1].To - Tolerance) throw new InvalidDataException("MS1205 Two beams share one floor edge, so its load has no clear support. Remove one.");
        }
        var used = new List<(double From, double To, Support Support)>(beams);
        foreach (var wall in found.Where(f => f.Support.Frame < 0).OrderBy(f => f.From).ThenByDescending(f => f.To))
        {
            double at = wall.From;
            foreach (var other in used.Where(o => o.To > wall.From && o.From < wall.To).OrderBy(o => o.From).ToArray())
            {
                if (other.From > at + Tolerance) used.Add((at, other.From, wall.Support));
                at = Math.Max(at, other.To);
            }
            if (wall.To > at + Tolerance) used.Add((at, wall.To, wall.Support));
        }
        return used;
    }

    private double Z(int node) => nodes[node].Position.Z;

    private static long Level(double z) => (long)Math.Round(z / Cell);

    /// <param name="Frame">Index of the frame element, or -1 for a wall edge.</param>
    private readonly record struct Support(int Frame, int I, int J);
}
