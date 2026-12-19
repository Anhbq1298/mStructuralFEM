using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>
/// All frame axes and area edges of a model, cut at every common point. One piece between two points exists once,
/// however many objects share it. That is why their meshes fit together.
/// </summary>
internal sealed class EdgeNet
{
    public const double Tolerance = 1e-4;
    private const double Cell = 4 * Tolerance;

    private readonly List<V3> points = [];
    private readonly Dictionary<(long, long, long), List<int>> cells = [];
    private readonly SortedSet<(int, int)> pieces = [];
    private readonly Dictionary<(int, int), int> cuts = [];
    private readonly Dictionary<(int, int), int[]> chains = [];
    private readonly Stack<(int A, int B, int Point)> log = new();

    public IReadOnlyList<V3> Points => points;
    public IReadOnlyCollection<(int A, int B)> Pieces => pieces;

    public static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);

    /// <summary>The point at a position. Positions within the tolerance are one point.</summary>
    public int Point(V3 p)
    {
        var (x, y, z) = Place(p);
        for (long i = x - 1; i <= x + 1; i++)
        for (long j = y - 1; j <= y + 1; j++)
        for (long k = z - 1; k <= z + 1; k++)
        {
            if (!cells.TryGetValue((i, j, k), out var near)) continue;
            foreach (int id in near) if ((points[id] - p).Length() <= Tolerance) return id;
        }
        if (!cells.TryGetValue((x, y, z), out var own)) cells[(x, y, z)] = own = [];
        own.Add(points.Count);
        points.Add(p);
        return points.Count - 1;
    }

    public void Build(IEnumerable<(int A, int B)> lines, CancellationToken token)
    {
        var raw = lines.Where(l => l.A != l.B).Select(l => Key(l.A, l.B)).Distinct().Order().ToArray();
        var on = raw.Select(_ => new List<(double At, int Point)>()).ToArray();
        var order = Enumerable.Range(0, raw.Length).OrderBy(i => Low(raw[i])).ThenBy(i => i).ToArray();
        for (int m = 0; m < order.Length; m++)
        {
            token.ThrowIfCancellationRequested();
            int i = order[m];
            double high = High(raw[i]) + Tolerance;
            for (int n = m + 1; n < order.Length && Low(raw[order[n]]) <= high; n++)
            {
                int j = order[n];
                if (!Crossing(raw[i], raw[j], out double s, out double t, out var at)) continue;
                int point = Point(at);
                on[i].Add((s, point));
                on[j].Add((t, point));
            }
        }
        var sorted = Enumerable.Range(0, points.Count).OrderBy(i => points[i].X).ThenBy(i => i).ToArray();
        var places = sorted.Select(i => points[i].X).ToArray();
        for (int i = 0; i < raw.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            var (a, b) = raw[i];
            var span = points[b] - points[a];
            double length = span.Length();
            double high = High(raw[i]) + Tolerance;
            int start = Array.BinarySearch(places, Low(raw[i]) - Tolerance);
            if (start < 0) start = ~start;
            while (start > 0 && places[start - 1] >= Low(raw[i]) - Tolerance) start--;
            for (int n = start; n < sorted.Length && places[n] <= high; n++)
            {
                int p = sorted[n];
                if (p == a || p == b) continue;
                var d = points[p] - points[a];
                double t = d.Dot(span) / (length * length);
                if (t > 0 && t < 1 && (d - span * t).Length() <= Tolerance) on[i].Add((t, p));
            }
            int[] chain = [a, .. on[i].Where(x => x.Point != a && x.Point != b).OrderBy(x => x.At).ThenBy(x => x.Point).Select(x => x.Point).Distinct(), b];
            chains[raw[i]] = chain;
            for (int n = 1; n < chain.Length; n++) pieces.Add(Key(chain[n - 1], chain[n]));
        }
    }

    /// <summary>Puts a new point on a piece. Objects that were processed earlier see it through Expand.</summary>
    public void Cut(int a, int b, int point)
    {
        if (!pieces.Remove(Key(a, b))) return;
        cuts[Key(a, b)] = point;
        log.Push((a, b, point));
        pieces.Add(Key(a, point));
        pieces.Add(Key(point, b));
    }

    public (int Points, int Cuts) Mark() => (points.Count, log.Count);

    /// <summary>Takes back every point and cut made after a mark.</summary>
    public void Return((int Points, int Cuts) mark)
    {
        while (log.Count > mark.Cuts)
        {
            var (a, b, point) = log.Pop();
            pieces.Remove(Key(a, point));
            pieces.Remove(Key(point, b));
            pieces.Add(Key(a, b));
            cuts.Remove(Key(a, b));
        }
        while (points.Count > mark.Points)
        {
            var p = points[^1];
            cells[Place(p)].Remove(points.Count - 1);
            points.RemoveAt(points.Count - 1);
        }
    }

    private static (long X, long Y, long Z) Place(V3 p) => ((long)Math.Floor(p.X / Cell), (long)Math.Floor(p.Y / Cell), (long)Math.Floor(p.Z / Cell));

    /// <summary>Points along a line of the model, from a to b.</summary>
    public int[] Chain(int a, int b)
    {
        var chain = chains[Key(a, b)];
        return Expand(a < b ? chain : [.. chain.Reverse()]);
    }

    /// <summary>The same path with the points that were added later.</summary>
    public int[] Expand(IReadOnlyList<int> path)
    {
        var result = new List<int> { path[0] };
        void Walk(int a, int b)
        {
            if (!cuts.TryGetValue(Key(a, b), out int point))
            {
                result.Add(b);
                return;
            }
            Walk(a, point);
            Walk(point, b);
        }
        for (int i = 1; i < path.Count; i++) Walk(path[i - 1], path[i]);
        return [.. result];
    }

    private double Low((int A, int B) l) => Math.Min(points[l.A].X, points[l.B].X);

    private double High((int A, int B) l) => Math.Max(points[l.A].X, points[l.B].X);

    // Interior crossing of two lines that are not parallel. Shared end points need no new point.
    private bool Crossing((int A, int B) first, (int A, int B) second, out double s, out double t, out V3 at)
    {
        s = t = 0;
        at = default;
        if (first.A == second.A || first.A == second.B || first.B == second.A || first.B == second.B) return false;
        var p = points[first.A];
        var q = points[second.A];
        var u = points[first.B] - p;
        var v = points[second.B] - q;
        for (int d = 1; d < 3; d++)
        {
            if (Math.Max(p[d], p[d] + u[d]) < Math.Min(q[d], q[d] + v[d]) - Tolerance ||
                Math.Max(q[d], q[d] + v[d]) < Math.Min(p[d], p[d] + u[d]) - Tolerance) return false;
        }
        var w = p - q;
        double a = u.Dot(u), b = u.Dot(v), c = v.Dot(v), e = u.Dot(w), f = v.Dot(w);
        double determinant = a * c - b * b;
        if (determinant <= 1e-12 * a * c) return false;
        s = (b * f - c * e) / determinant;
        t = (a * f - b * e) / determinant;
        double byS = Tolerance / Math.Sqrt(a);
        double byT = Tolerance / Math.Sqrt(c);
        if (s < -byS || s > 1 + byS || t < -byT || t > 1 + byT) return false;
        at = p + u * s;
        return (at - (q + v * t)).Length() <= Tolerance;
    }
}
