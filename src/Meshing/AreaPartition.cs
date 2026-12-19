using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>
/// Splits one area into regions along the frames, walls and openings in it. Where a corner turns inward, or a line or
/// column stops inside, cut lines that exist only in the mesh are tried. They stay only if they give good four sided regions.
/// </summary>
internal sealed class AreaPartition
{
    private const double Straight = Math.PI / 180;
    private const double Snap = 10 * Math.PI / 180;
    private const double Probe = 10 * EdgeNet.Tolerance;

    private readonly EdgeNet net;
    private readonly AreaPlane plane;
    private readonly string name;
    private readonly SortedDictionary<int, P2> at = [];
    private readonly Dictionary<int, List<int>> links = [];
    private int cuts;

    private AreaPartition(EdgeNet net, AreaPlane plane, IReadOnlyList<int> outline, string name)
    {
        this.net = net;
        this.plane = plane;
        this.name = name;
        for (int i = 0; i < net.Points.Count; i++)
        {
            if (Math.Abs(plane.Height(net.Points[i])) > EdgeNet.Tolerance) continue;
            var p = plane.To(net.Points[i]);
            if (plane.InOutline(p)) Place(i, p);
        }
        // Corners of a slightly warped area are off the plane but still belong to it.
        for (int i = 0; i < outline.Count; i++)
        {
            var chain = net.Chain(outline[i], outline[(i + 1) % outline.Count]);
            foreach (int id in chain) Place(id, plane.To(net.Points[id]));
            for (int n = 1; n < chain.Length; n++) Link(chain[n - 1], chain[n]);
        }
        foreach (var (a, b) in net.Pieces)
        {
            if (at.ContainsKey(a) && at.ContainsKey(b) && plane.InOutline((at[a] + at[b]) * 0.5)) Link(a, b);
        }
    }

    public static List<MeshRegion> Regions(EdgeNet net, AreaPlane plane, IReadOnlyList<int> outline, string name, double size, CancellationToken token)
    {
        var raw = new AreaPartition(net, plane, outline, name).Trace();
        var open = raw.Where(r => !r.Simple).ToList();
        var kept = new List<MeshRegion>();
        var mark = net.Mark();
        while (open.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            var work = new AreaPartition(net, plane, outline, name);
            work.Connect(kept, token);
            var regions = work.Trace();
            var bad = open.Where(r => regions.Any(n => r.Contains(n.Probe) && !n.CanMap(60, 0.4 * size))).ToArray();
            if (bad.Length == 0)
            {
                raw = regions;
                break;
            }
            net.Return(mark);
            kept.AddRange(bad);
            open.RemoveAll(bad.Contains);
        }
        foreach (var region in raw) region.Mapped = region.CanMap(45, 0);
        return raw;
    }

    private void Place(int id, P2 p)
    {
        at[id] = p;
        links.TryAdd(id, []);
    }

    private void Link(int a, int b)
    {
        if (links[a].Contains(b)) return;
        links[a].Add(b);
        links[b].Add(a);
    }

    private double Direction(int from, int to) => (at[to] - at[from]).Angle();

    private static double Turn(double angle)
    {
        angle %= 2 * Math.PI;
        return angle < 0 ? angle + 2 * Math.PI : angle;
    }

    private void Connect(IReadOnlyList<MeshRegion> kept, CancellationToken token)
    {
        // A column inside the area gets a line each way in both main directions, so that it becomes a corner of four faces.
        foreach (int id in at.Keys.Where(id => links[id].Count == 0 && plane.Holds(at[id]) && !kept.Any(r => r.Contains(at[id]))).ToArray())
        {
            for (int quarter = 0; quarter < 4; quarter++)
            {
                double angle = quarter * Math.PI / 2;
                if (links[id].Any(n => Math.Abs(Math.IEEERemainder(Direction(id, n) - angle, 2 * Math.PI)) <= 1.5 * Snap)) continue;
                Shoot(id, angle, angle - Snap, angle + Snap);
            }
        }
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (int id in at.Keys.ToArray())
            {
                token.ThrowIfCancellationRequested();
                while (Gap(id, kept) is var (start, size))
                {
                    changed = true;
                    Resolve(id, start, size);
                }
            }
        }
    }

    // A sector of the area at a point that is wider than a straight line.
    private (double Start, double Size)? Gap(int id, IReadOnlyList<MeshRegion> kept)
    {
        if (links[id].Count == 0) return null;
        var angles = links[id].Select(n => Direction(id, n)).Order().ToArray();
        for (int i = 0; i < angles.Length; i++)
        {
            double size = i + 1 < angles.Length ? angles[i + 1] - angles[i] : angles[0] + 2 * Math.PI - angles[i];
            if (size <= Math.PI + Straight) continue;
            var (s, c) = Math.SinCos(angles[i] + size / 2);
            var probe = at[id] + new P2(c, s) * Probe;
            if (plane.Holds(probe) && !kept.Any(r => r.Contains(probe))) return (angles[i], size);
        }
        return null;
    }

    private void Resolve(int id, double start, double size)
    {
        double low = start + size - Math.PI;
        double high = start + Math.PI;
        double angle = size >= 2 * Math.PI - 1e-9 || Cast(id, high).Distance <= Cast(id, low).Distance ? high : low;
        Shoot(id, angle, low, high);
    }

    private void Shoot(int id, double angle, double low, double high)
    {
        if (++cuts > 5000) throw new InvalidDataException($"MS1205 The outline of {name} is too complex to mesh.");
        var hit = Cast(id, angle);
        var from = at[id];
        // Prefer a near existing point over a new one next to it.
        foreach (var (other, distance) in at.Where(p => p.Key != id).Select(p => (p.Key, Distance: (p.Value - from).Length()))
            .Where(p => p.Distance <= hit.Distance + EdgeNet.Tolerance).OrderBy(p => p.Distance).ThenBy(p => p.Key))
        {
            double direction = Direction(id, other);
            double off = Math.IEEERemainder(direction - angle, 2 * Math.PI);
            if (Math.Abs(off) > Snap || Turn(direction - low + Straight / 2) > high - low + Straight) continue;
            if (Cast(id, direction).Point != other) continue;
            Link(id, other);
            return;
        }
        if (hit.Point >= 0)
        {
            Link(id, hit.Point);
            return;
        }
        var (a, b) = hit.Edge;
        int point = net.Point(net.Points[a] + (net.Points[b] - net.Points[a]) * hit.Share);
        Place(point, plane.To(net.Points[point]));
        links[a].Remove(b);
        links[b].Remove(a);
        net.Cut(a, b, point);
        Link(a, point);
        Link(point, b);
        Link(id, point);
    }

    private readonly record struct Hit(double Distance, int Point, (int A, int B) Edge, double Share);

    // The first point or edge along a direction.
    private Hit Cast(int id, double angle)
    {
        var (s, c) = Math.SinCos(angle);
        var way = new P2(c, s);
        var from = at[id];
        var best = new Hit(double.PositiveInfinity, -1, default, 0);
        foreach (var (other, p) in at)
        {
            if (other == id) continue;
            var d = p - from;
            double t = d.Dot(way);
            if (t > EdgeNet.Tolerance / 2 && t < best.Distance && Math.Abs(d.Cross(way)) <= EdgeNet.Tolerance) best = new(t, other, default, 0);
        }
        foreach (var (a, near) in links)
        foreach (int b in near)
        {
            if (b < a || a == id || b == id) continue;
            var edge = at[b] - at[a];
            double across = way.Cross(edge);
            if (Math.Abs(across) <= 1e-12 * edge.Length()) continue;
            var gap = at[a] - from;
            double t = gap.Cross(edge) / across;
            double share = gap.Cross(way) / across;
            if (t <= EdgeNet.Tolerance / 2 || t >= best.Distance - EdgeNet.Tolerance || share is < 0 or > 1) continue;
            best = new(t, -1, (a, b), share);
        }
        if (double.IsInfinity(best.Distance)) throw new InvalidDataException($"MS1205 A line of {name} leaves its outline.");
        return best;
    }

    private List<MeshRegion> Trace()
    {
        var sorted = at.Keys.ToDictionary(id => id, id => links[id].OrderBy(n => Direction(id, n)).ToArray());
        var used = new HashSet<(int, int)>();
        var regions = new List<MeshRegion>();
        var inner = new List<(int[] Walk, P2 Probe)>();
        foreach (int start in at.Keys)
        foreach (int second in sorted[start])
        {
            if (used.Contains((start, second))) continue;
            var walk = new List<int>();
            for (var (a, b) = (start, second); used.Add((a, b));)
            {
                walk.Add(a);
                var around = sorted[b];
                (a, b) = (b, around[(Array.IndexOf(around, a) + around.Length - 1) % around.Length]);
            }
            // A place just left of the first line of the walk.
            var along = at[second] - at[start];
            var probe = at[start] + along * 0.5 + new P2(-along.Y, along.X) * (Probe / along.Length());
            if (!plane.Holds(probe)) continue;
            var region = new MeshRegion(plane, net, [.. walk], probe);
            if (region.Size > EdgeNet.Tolerance * EdgeNet.Tolerance) regions.Add(region);
            else inner.Add(([.. walk], probe));
        }
        foreach (var (walk, probe) in inner) Around(probe, regions).AddInner(walk);
        foreach (int id in at.Keys.Where(id => links[id].Count == 0 && plane.Holds(at[id]))) Around(at[id], regions).Points.Add(id);
        return regions;
    }

    private MeshRegion Around(P2 p, List<MeshRegion> regions) =>
        regions.Where(r => r.Contains(p)).MinBy(r => r.Size) ?? throw new InvalidDataException($"MS1205 A line of {name} has no region around it.");
}
