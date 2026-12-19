namespace Structural.Analysis.Meshing;

/// <summary>
/// Fills any region with quads. Triangles near equilateral come first, spaced about twice the element size. Each is then split
/// into three quads at its centre and the middles of its sides, so every region works and only even edge counts are needed.
/// </summary>
internal sealed class RegionMesher
{
    private const double Gradation = 0.3;

    private readonly MeshRegion region;
    private readonly double size;
    private readonly List<P2> places;
    private readonly int fixedCount;
    private readonly List<(int A, int B)> lines;
    private readonly double[] spacing;

    /// <summary>Places holds the nodes that may not move: ends of lines between every second edge node, and columns.</summary>
    public RegionMesher(MeshRegion region, double size, IReadOnlyList<P2> places, IReadOnlyList<(int A, int B)> lines)
    {
        this.region = region;
        this.size = 2 * size;
        this.places = [.. places];
        this.lines = [.. lines];
        fixedCount = places.Count;
        spacing = new double[fixedCount];
        var sums = new (double Length, int Count)[fixedCount];
        foreach (var (a, b) in lines)
        {
            double length = (places[a] - places[b]).Length();
            sums[a] = (sums[a].Length + length, sums[a].Count + 1);
            sums[b] = (sums[b].Length + length, sums[b].Count + 1);
        }
        for (int i = 0; i < fixedCount; i++)
        {
            spacing[i] = Math.Min(this.size, sums[i].Count > 0 ? sums[i].Length / sums[i].Count
                : Enumerable.Range(0, fixedCount).Where(j => j != i).Min(j => (places[i] - places[j]).Length()));
        }
    }

    /// <summary>Nodes after the given ones are new. Middle gives the node on each line, as a negative key.</summary>
    public (IReadOnlyList<P2> Places, List<int[]> Quads) Run(IReadOnlyDictionary<(int, int), int> middle, IReadOnlyList<P2> middles, CancellationToken token)
    {
        Seed();
        var triangles = Triangles();
        for (int round = 0; round < 20; round++)
        {
            token.ThrowIfCancellationRequested();
            if (round < 14) Populate(triangles);
            triangles = Triangles();
            Centre(triangles);
            triangles = Triangles();
        }
        return Split(triangles, middle, middles, token);
    }

    private double SizeAt(P2 p)
    {
        double s = size;
        for (int i = 0; i < fixedCount; i++)
        {
            if (spacing[i] >= s) continue;
            s = Math.Min(s, spacing[i] + Gradation * (places[i] - p).Length());
        }
        return s;
    }

    private double Clearance(P2 p) => lines.Count == 0 ? double.PositiveInfinity : lines.Min(l => p.DistanceToSegment(places[l.A], places[l.B]));

    private void Seed()
    {
        double lowX = places.Min(p => p.X), highX = places.Max(p => p.X), lowY = places.Min(p => p.Y), highY = places.Max(p => p.Y);
        double rise = size * Math.Sqrt(3) / 2;
        int row = 0;
        for (double y = lowY + rise / 2; y < highY; y += rise, row++)
        for (double x = lowX + size * (row % 2 == 0 ? 0.25 : 0.75); x < highX; x += size)
        {
            var p = new P2(x, y);
            double s = SizeAt(p);
            if (region.Contains(p) && Clearance(p) > 0.5 * s && places.Take(fixedCount).All(q => (q - p).Length() > 0.65 * s)) places.Add(p);
        }
    }

    private List<(int A, int B, int C)> Triangles()
    {
        var work = new Triangulation(places);
        foreach (var (a, b) in lines)
        {
            if (!work.Hold(a, b)) throw new InvalidDataException("MS1205 A line inside a shell could not be kept in its mesh.");
        }
        work.Relax();
        return [.. work.Triangles.Where(t => region.Contains((places[t.A] + places[t.B] + places[t.C]) * (1d / 3)))];
    }

    // Removes crowded nodes and adds one where a triangle is too large.
    private void Populate(List<(int A, int B, int C)> triangles)
    {
        var added = new List<P2>();
        foreach (var (a, b, c) in triangles)
        {
            var (p, q, r) = (places[a], places[b], places[c]);
            var u = q - p;
            var v = r - p;
            double twice = 2 * u.Cross(v);
            var centre = p + new P2((v.Y * u.Dot(u) - u.Y * v.Dot(v)) / twice, (u.X * v.Dot(v) - v.X * u.Dot(u)) / twice);
            double radius = (centre - p).Length();
            var spot = region.Contains(centre) ? centre : (p + q + r) * (1d / 3);
            double s = SizeAt(spot);
            if (radius < 0.78 * s || Clearance(spot) < 0.4 * s || places.Concat(added).Any(o => (o - spot).Length() < 0.65 * s)) continue;
            added.Add(spot);
        }
        for (int i = places.Count - 1; i >= fixedCount; i--)
        {
            double s = SizeAt(places[i]);
            bool crowded = Clearance(places[i]) < 0.35 * s;
            for (int j = 0; j < i && !crowded; j++) crowded = (places[i] - places[j]).Length() < 0.6 * s;
            if (crowded) places.RemoveAt(i);
        }
        places.AddRange(added);
    }

    // Moves each free node to the weighted centre of the triangles around it.
    private void Centre(List<(int A, int B, int C)> triangles)
    {
        var sum = new P2[places.Count];
        var weight = new double[places.Count];
        foreach (var (a, b, c) in triangles)
        {
            double area = (places[b] - places[a]).Cross(places[c] - places[a]);
            var middle = (places[a] + places[b] + places[c]) * (1d / 3);
            foreach (int i in new[] { a, b, c })
            {
                sum[i] += middle * area;
                weight[i] += area;
            }
        }
        for (int i = fixedCount; i < places.Count; i++)
        {
            if (weight[i] > 0) places[i] = sum[i] * (1 / weight[i]);
        }
    }

    private (IReadOnlyList<P2>, List<int[]>) Split(List<(int A, int B, int C)> triangles, IReadOnlyDictionary<(int, int), int> middle,
        IReadOnlyList<P2> middles, CancellationToken token)
    {
        // Fixed nodes, then given middles, then everything free.
        var all = new List<P2>(places.Take(fixedCount));
        all.AddRange(middles);
        var number = Enumerable.Range(0, fixedCount).ToList();
        int still = all.Count;
        for (int i = fixedCount; i < places.Count; i++)
        {
            number.Add(all.Count);
            all.Add(places[i]);
        }
        var sides = new Dictionary<(int, int), int>();
        var uses = new Dictionary<(int, int), int>();
        int Side(int a, int b)
        {
            var key = EdgeNet.Key(a, b);
            uses[key] = uses.GetValueOrDefault(key) + 1;
            if (middle.TryGetValue(key, out int given)) return fixedCount + given;
            if (sides.TryGetValue(key, out int known)) return known;
            all.Add((places[a] + places[b]) * 0.5);
            return sides[key] = all.Count - 1;
        }
        var quads = new List<int[]>();
        foreach (var (a, b, c) in triangles)
        {
            int ab = Side(a, b), bc = Side(b, c), ca = Side(c, a);
            all.Add((places[a] + places[b] + places[c]) * (1d / 3));
            int hub = all.Count - 1;
            quads.Add([number[a], ab, hub, ca]);
            quads.Add([number[b], bc, hub, ab]);
            quads.Add([number[c], ca, hub, bc]);
        }
        if (uses.Any(u => u.Value == 1 && !middle.ContainsKey(u.Key)) || middle.Keys.Any(k => !uses.ContainsKey(k)))
        {
            throw new InvalidDataException("MS1205 A shell region could not be filled. Simplify the lines in it.");
        }
        QuadSmoother.Run(all, still, quads, token);
        return (all, quads);
    }
}
