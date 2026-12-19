namespace Structural.Analysis.Meshing;

/// <summary>Constrained Delaunay triangulation. Points go in one at a time and edges are flipped until no circle holds another point.</summary>
internal sealed class Triangulation
{
    private const double Flat = 1e-11;

    private readonly List<P2> points = [];
    // Corners of each triangle, counter clockwise, and the triangle across the side opposite each corner.
    private readonly List<int[]> corners = [];
    private readonly List<int[]> near = [];
    private readonly HashSet<(int, int)> held = [];
    private int last;

    public Triangulation(IReadOnlyList<P2> all)
    {
        double lowX = all.Min(p => p.X), lowY = all.Min(p => p.Y);
        double span = Math.Max(all.Max(p => p.X) - lowX, all.Max(p => p.Y) - lowY) + 1;
        points.AddRange([new(lowX - 20 * span, lowY - 15 * span), new(lowX + 25 * span, lowY - 12 * span), new(lowX + 2 * span, lowY + 30 * span)]);
        corners.Add([0, 1, 2]);
        near.Add([-1, -1, -1]);
        foreach (var p in all) Insert(p);
    }

    /// <summary>Triangles between the given points, numbered as they were supplied.</summary>
    public IEnumerable<(int A, int B, int C)> Triangles =>
        corners.Where(t => t.All(i => i > 2) && Area(points[t[0]], points[t[1]], points[t[2]]) > 1e-9).Select(t => (t[0] - 3, t[1] - 3, t[2] - 3));

    private static double Area(P2 a, P2 b, P2 c) => (b - a).Cross(c - a);

    private static bool InCircle(P2 a, P2 b, P2 c, P2 d)
    {
        var (p, q, r) = (a - d, b - d, c - d);
        double det = p.Dot(p) * q.Cross(r) - q.Dot(q) * p.Cross(r) + r.Dot(r) * p.Cross(q);
        return det > 1e-11 * (1 + p.Dot(p) * q.Dot(q));
    }

    private void Insert(P2 p)
    {
        int id = points.Count;
        points.Add(p);
        int t = Find(p);
        var v = corners[t];
        int side = -1;
        for (int i = 0; i < 3; i++)
        {
            var a = points[v[(i + 1) % 3]];
            var b = points[v[(i + 2) % 3]];
            if (Area(a, b, p) <= Flat * (1 + (b - a).Dot(b - a))) side = i;
        }
        if (side < 0) SplitTriangle(t, id);
        else SplitSide(t, side, id);
        last = t;
    }

    private int Find(P2 p)
    {
        int t = last;
        for (int step = 0; step < 4 * corners.Count + 10; step++)
        {
            int next = -1;
            double worst = -1e-12;
            for (int i = 0; i < 3; i++)
            {
                double area = Area(points[corners[t][(i + 1) % 3]], points[corners[t][(i + 2) % 3]], p);
                if (area >= worst || near[t][i] < 0) continue;
                worst = area;
                next = near[t][i];
            }
            if (next < 0) return t;
            t = next;
        }
        return t;
    }

    private int New()
    {
        corners.Add([]);
        near.Add([]);
        return corners.Count - 1;
    }

    private void Set(int t, int[] v, int[] n) => (corners[t], near[t]) = (v, n);

    private void Relink(int t, int from, int to)
    {
        if (t >= 0) near[t][Array.IndexOf(near[t], from)] = to;
    }

    private void SplitTriangle(int t, int p)
    {
        var (v, n) = (corners[t], near[t]);
        int u = New(), w = New();
        Set(t, [p, v[1], v[2]], [n[0], u, w]);
        Set(u, [p, v[2], v[0]], [n[1], w, t]);
        Set(w, [p, v[0], v[1]], [n[2], t, u]);
        Relink(n[1], t, u);
        Relink(n[2], t, w);
        foreach (int x in new[] { t, u, w }) Legalize(x);
    }

    private void SplitSide(int t, int side, int p)
    {
        int other = near[t][side];
        int a = corners[t][side], b = corners[t][(side + 1) % 3], c = corners[t][(side + 2) % 3];
        int ca = near[t][(side + 1) % 3], ab = near[t][(side + 2) % 3];
        int at = Array.IndexOf(near[other], t);
        int d = corners[other][at];
        int bd = near[other][(at + 1) % 3], dc = near[other][(at + 2) % 3];
        int u = New(), w = New();
        Set(t, [p, a, b], [ab, other, u]);
        Set(u, [p, c, a], [ca, t, w]);
        Set(other, [p, b, d], [bd, w, t]);
        Set(w, [p, d, c], [dc, u, other]);
        Relink(ca, t, u);
        Relink(dc, other, w);
        foreach (int x in new[] { t, u, other, w }) Legalize(x);
    }

    // The new point is always the first corner.
    private void Legalize(int start)
    {
        var stack = new Stack<int>([start]);
        while (stack.TryPop(out int t))
        {
            int u = near[t][0];
            if (u < 0) continue;
            var v = corners[t];
            int d = corners[u][Array.IndexOf(near[u], t)];
            if (held.Contains(EdgeNet.Key(v[1], v[2])) || !InCircle(points[v[0]], points[v[1]], points[v[2]], points[d]) || !Convex(t, 0)) continue;
            Flip(t, 0);
            stack.Push(t);
            stack.Push(u);
        }
    }

    private bool Convex(int t, int side)
    {
        int u = near[t][side];
        if (u < 0) return false;
        var p = points[corners[t][side]];
        var b = points[corners[t][(side + 1) % 3]];
        var c = points[corners[t][(side + 2) % 3]];
        var d = points[corners[u][Array.IndexOf(near[u], t)]];
        double least = Flat * (1 + (b - c).Dot(b - c));
        return Area(p, b, d) > least && Area(p, d, c) > least;
    }

    private void Flip(int t, int side)
    {
        int u = near[t][side];
        int p = corners[t][side], b = corners[t][(side + 1) % 3], c = corners[t][(side + 2) % 3];
        int cp = near[t][(side + 1) % 3], pb = near[t][(side + 2) % 3];
        int at = Array.IndexOf(near[u], t);
        int d = corners[u][at];
        int bd = near[u][(at + 1) % 3], dc = near[u][(at + 2) % 3];
        Set(t, [p, b, d], [bd, u, pb]);
        Set(u, [p, d, c], [dc, cp, t]);
        Relink(bd, u, t);
        Relink(cp, t, u);
    }

    /// <summary>Makes the line between two points a side of the triangles, by turning the sides that cross it (Sloan, 1993).</summary>
    public bool Hold(int from, int to)
    {
        int a = from + 3, b = to + 3;
        // Points on one straight edge differ from it by rounding only. They do not count as crossing.
        int Side(int i, int j, int k)
        {
            double area = Area(points[i], points[j], points[k]);
            return Math.Abs(area) <= 1e-9 * (points[j] - points[i]).Length() ? 0 : Math.Sign(area);
        }
        bool Crosses(int c, int d) => c != a && c != b && d != a && d != b && Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0;
        var open = new Queue<(int, int)>();
        foreach (var t in corners)
        for (int i = 0; i < 3; i++)
        {
            int c = t[(i + 1) % 3], d = t[(i + 2) % 3];
            if (c < d && Crosses(c, d)) open.Enqueue((c, d));
        }
        for (int left = 200 + 50 * open.Count * open.Count; open.TryDequeue(out var side); left--)
        {
            if (left == 0 || held.Contains(EdgeNet.Key(side.Item1, side.Item2))) return false;
            int t = corners.FindIndex(v => v.Contains(side.Item1) && v.Contains(side.Item2));
            int at = Array.FindIndex(corners[t], v => v != side.Item1 && v != side.Item2);
            if (!Convex(t, at))
            {
                open.Enqueue(side);
                continue;
            }
            int p = corners[t][at];
            int q = corners[near[t][at]][Array.IndexOf(near[near[t][at]], t)];
            Flip(t, at);
            if (Crosses(p, q)) open.Enqueue((p, q));
        }
        held.Add(EdgeNet.Key(a, b));
        return corners.Any(t => t.Contains(a) && t.Contains(b));
    }

    /// <summary>Restores the circle rule after lines were held.</summary>
    public void Relax()
    {
        for (int round = 0; round < 50; round++)
        {
            bool changed = false;
            for (int t = 0; t < corners.Count; t++)
            for (int i = 0; i < 3; i++)
            {
                int u = near[t][i];
                if (u < 0 || held.Contains(EdgeNet.Key(corners[t][(i + 1) % 3], corners[t][(i + 2) % 3]))) continue;
                int d = corners[u][Array.IndexOf(near[u], t)];
                if (!InCircle(points[corners[t][0]], points[corners[t][1]], points[corners[t][2]], points[d]) || !Convex(t, i)) continue;
                Flip(t, i);
                changed = true;
            }
            if (!changed) return;
        }
    }
}
