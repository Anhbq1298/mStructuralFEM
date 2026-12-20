using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Meshes points first, then edges, then faces, so that objects that touch share their nodes.</summary>
internal sealed class AutoMesh
{
    private readonly PhysicalModel model;
    private readonly EdgeNet net = new();
    private readonly Dictionary<int, int> nodes = [];
    private readonly List<V3> positions;
    private readonly List<string> stories;
    private readonly Dictionary<(int, int), int[]> inner = [];
    private readonly List<string> notes = [];
    private readonly List<HeldNode> held = [];
    private EdgeCounts counts = null!;
    private double size;

    private AutoMesh(PhysicalModel model)
    {
        this.model = model;
        positions = [.. model.Points.Select(p => p.Position)];
        stories = [.. model.Points.Select(p => p.Story.Value)];
    }

    public static MeshTopology Build(PhysicalModel model, MeshSettings settings, CancellationToken token) => new AutoMesh(model).Run(settings, token);

    private MeshTopology Run(MeshSettings settings, CancellationToken token)
    {
        var joint = new Dictionary<ObjectId, int>();
        foreach (var (point, index) in model.Points.Select((p, i) => (p, i)))
        {
            int id = net.Point(point.Position);
            if (!nodes.TryAdd(id, index))
            {
                throw new InvalidDataException($"MS1205 Joints {model.Points[nodes[id]].Label} and {point.Label} are closer than {EdgeNet.Tolerance * 1000:0.#} mm. Merge them before meshing.");
            }
            joint.Add(point.Id, id);
        }
        var membranes = model.Definitions.ShellSections.Where(s => s.Modeling == ShellModelingType.Membrane).Select(s => s.Id).ToHashSet();
        bool Meshed(AreaObject a) => a.Role == AreaRole.Wall || a.Role == AreaRole.Floor && !membranes.Contains(a.Section);
        var lines = model.Frames.Select(f => (joint[f.I], joint[f.J])).ToList();
        foreach (var area in model.Areas.Where(a => Meshed(a) || a.Role == AreaRole.Opening))
        {
            for (int i = 0; i < area.Corners.Length; i++) lines.Add((joint[area.Corners[i]], joint[area.Corners[(i + 1) % area.Corners.Length]]));
        }
        net.Build(lines, token);

        var openings = model.Areas.Where(a => a.Role == AreaRole.Opening).Select(a => (a.Label, a.Story, Corners: Corners(a))).ToArray();
        var placed = new HashSet<string>();
        var planes = new AreaPlane?[model.Areas.Length];
        var regions = new List<MeshRegion>();
        for (int n = 0; n < model.Areas.Length; n++)
        {
            token.ThrowIfCancellationRequested();
            var area = model.Areas[n];
            if (area.Role == AreaRole.Opening) continue;
            string name = $"{(area.IsWall ? "Wall" : "Floor")} {area.Label} at {area.Story.Value}";
            var plane = planes[n] = new AreaPlane(Corners(area));
            foreach (var opening in openings.Where(o => plane.Contains(o.Corners)))
            {
                if (!Meshed(area)) throw new InvalidDataException($"MS1205 Opening {opening.Label} lies in {name}, which is a membrane and is not meshed.");
                plane.Open(opening.Corners);
                placed.Add($"{opening.Label}@{opening.Story.Value}");
            }
            if (!Meshed(area)) continue;
            if (plane.Warp > 0.02 * Math.Sqrt(plane.Area)) notes.Add($"{name} is warped by {plane.Warp * 1000:0.#} mm.");
            foreach (var region in AreaPartition.Regions(net, plane, [.. area.Corners.Select(c => joint[c])], name, settings.MaximumSize, token))
            {
                region.Area = n;
                regions.Add(region);
            }
        }
        if (openings.FirstOrDefault(o => !placed.Contains($"{o.Label}@{o.Story.Value}")) is { Label: not null } lost)
        {
            throw new InvalidDataException($"MS1205 Opening {lost.Label} at {lost.Story.Value} is not inside one floor or wall.");
        }
        // Later areas can cut edges of earlier ones, so the sides are read only now.
        double expected = planes.Where((_, i) => Meshed(model.Areas[i])).Sum(p => p?.Area ?? 0) / (settings.MaximumSize * settings.MaximumSize);
        if (expected > 1e6) throw new InvalidDataException($"MS1205 The element size asks for about {expected:0} shell elements. Choose a larger size.");
        size = settings.MaximumSize;
        counts = new(net, regions, settings.MaximumSize, token);

        var frames = model.Frames.Select(f => Path(net.Chain(joint[f.I], joint[f.J]), f.Story.Value)).ToArray();
        var areas = model.Areas.Select(_ => new List<int[]>()).ToArray();
        foreach (var region in regions)
        {
            token.ThrowIfCancellationRequested();
            if (region.Mapped) Map(region, areas[region.Area]);
            else Fill(region, areas[region.Area], token);
        }
        var supports = Supports(model.Areas.Where(Meshed).SelectMany(a => a.Corners.Select((c, i) =>
            Path(net.Chain(joint[c], joint[a.Corners[(i + 1) % a.Corners.Length]]), a.Story.Value))));
        return new([.. Enumerable.Range(model.Points.Length, positions.Count - model.Points.Length).Select(i => (positions[i], stories[i], supports.GetValueOrDefault(i)))], frames, areas, planes, held, Report(frames, areas));
    }

    // A node between two joints of a shell edge is held in the directions in which both are.
    private Dictionary<int, Restraint> Supports(IEnumerable<int[]> edges)
    {
        var supports = new Dictionary<int, Restraint>();
        foreach (var edge in edges)
        {
            int last = 0;
            for (int i = 1; i < edge.Length; i++)
            {
                if (edge[i] >= model.Points.Length) continue;
                var shared = model.Points[edge[last]].Restraints & model.Points[edge[i]].Restraints;
                var (from, to) = (positions[edge[last]], positions[edge[i]]);
                for (int n = last + 1; n < i; n++)
                {
                    // Walls above and below one edge share it.
                    if (shared != Restraint.Free && !supports.ContainsKey(edge[n]))
                    {
                        double t = (positions[edge[n]] - from).Length() / (to - from).Length();
                        held.Add(new(edge[n], edge[last], 1 - t, shared));
                        held.Add(new(edge[n], edge[i], t, shared));
                    }
                    supports[edge[n]] = supports.GetValueOrDefault(edge[n]) | shared;
                }
                last = i;
            }
        }
        return supports;
    }

    private string Name(int area) => $"{(model.Areas[area].IsWall ? "Wall" : "Floor")} {model.Areas[area].Label} at {model.Areas[area].Story.Value}";

    private V3[] Corners(AreaObject area)
    {
        points ??= model.Points.ToDictionary(p => p.Id, p => p.Position);
        return [.. area.Corners.Select(c => points[c])];
    }

    private Dictionary<ObjectId, V3>? points;

    private MeshReport Report(int[][] frames, List<int[]>[] areas)
    {
        int below = 0, total = 0;
        double low = 90, high = 90, aspect = 1;
        int sharpest = -1;
        var at = default(V3);
        for (int n = 0; n < areas.Length; n++)
        {
            foreach (var q in areas[n])
            {
                var quality = QuadQuality.Of(positions[q[0]], positions[q[1]], positions[q[2]], positions[q[3]]);
                if (!(quality.Jacobian > 1e-3)) throw new InvalidDataException($"MS1205 {Name(n)} cannot be meshed without a folded element. Simplify its outline or the lines in it.");
                total++;
                if (quality.MinimumAngle < low) (sharpest, at) = (n, positions[q[0]]);
                if (!quality.IsGood) below++;
                low = Math.Min(low, quality.MinimumAngle);
                high = Math.Max(high, quality.MaximumAngle);
                aspect = Math.Max(aspect, quality.Aspect);
            }
        }
        if (low < 20) notes.Add(FormattableString.Invariant($"{Name(sharpest)} has a corner of {low:0.#} degrees near ({at.X:0.##}, {at.Y:0.##}, {at.Z:0.##}) m. Check for lines or columns that almost touch."));
        return new(positions.Count, frames.Sum(f => f.Length - 1), total, below, low, high, aspect, [.. notes.Distinct()]);
    }

    private int Add(V3 position, string story)
    {
        positions.Add(position);
        stories.Add(story);
        return positions.Count - 1;
    }

    private int Node(int point, string story)
    {
        if (!nodes.TryGetValue(point, out int node)) nodes[point] = node = Add(net.Points[point], story);
        return node;
    }

    /// <summary>All nodes along a path of net points.</summary>
    private int[] Path(int[] chain, string story)
    {
        var path = new List<int> { Node(chain[0], story) };
        for (int i = 1; i < chain.Length; i++)
        {
            int a = chain[i - 1], b = chain[i];
            var key = EdgeNet.Key(a, b);
            if (!inner.TryGetValue(key, out var between))
            {
                int count = counts[a, b];
                var (from, to) = (net.Points[key.Item1], net.Points[key.Item2]);
                inner[key] = between = [.. Enumerable.Range(1, count - 1).Select(n => Add(from + (to - from) * ((double)n / count), story))];
            }
            path.AddRange(a < b ? between : between.Reverse());
            path.Add(Node(b, story));
        }
        return [.. path];
    }

    private void Map(MeshRegion region, List<int[]> quads)
    {
        string story = model.Areas[region.Area].Story.Value;
        var plane = region.Plane;
        var sides = region.Sides.Select(s => Path(s, story)).ToArray();
        int[] bottom = sides[0], right = sides[1], top = [.. sides[2].Reverse()], left = [.. sides[3].Reverse()];
        P2[] Flat(int[] side) => [.. side.Select(i => plane.To(positions[i]))];
        double Height(int node) => plane.Height(positions[node]);
        var places = QuadGrid.Between(Flat(bottom), Flat(right), Flat(top), Flat(left));
        int n = bottom.Length - 1;
        int m = left.Length - 1;
        var grid = new int[n + 1, m + 1];
        for (int j = 0; j <= m; j++)
        for (int i = 0; i <= n; i++)
        {
            if (j == 0 || j == m || i == 0 || i == n)
            {
                grid[i, j] = j == 0 ? bottom[i] : j == m ? top[i] : i == 0 ? left[j] : right[j];
                continue;
            }
            double s = (double)i / n, r = (double)j / m;
            double height = plane.Warp <= EdgeNet.Tolerance ? 0 : (1 - r) * Height(bottom[i]) + r * Height(top[i]) + (1 - s) * Height(left[j]) + s * Height(right[j])
                - (1 - r) * ((1 - s) * Height(bottom[0]) + s * Height(bottom[n])) - r * ((1 - s) * Height(top[0]) + s * Height(top[n]));
            grid[i, j] = Add(plane.From(places[i, j], height), story);
        }
        for (int j = 0; j < m; j++)
        for (int i = 0; i < n; i++) quads.Add([grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]]);
    }

    private void Fill(MeshRegion region, List<int[]> quads, CancellationToken token)
    {
        string story = model.Areas[region.Area].Story.Value;
        var plane = region.Plane;
        var index = new Dictionary<int, int>();
        var known = new List<int>();
        int Use(int node)
        {
            if (index.TryGetValue(node, out int at)) return at;
            known.Add(node);
            return index[node] = known.Count - 1;
        }
        // Every second node along the lines starts a triangle side. The node between them becomes the middle of that side.
        var middle = new Dictionary<(int, int), int>();
        var middles = new List<int>();
        foreach (var walk in region.Walks)
        {
            var path = Path(walk, story);
            for (int i = 0; i + 2 < path.Length; i += 2)
            {
                if (middle.TryAdd(EdgeNet.Key(Use(path[i]), Use(path[i + 2])), middles.Count)) middles.Add(path[i + 1]);
            }
        }
        foreach (int point in region.Points) Use(Node(point, story));
        P2 Flat(int node) => plane.To(positions[node]);
        int[] given = [.. known, .. middles];
        (IReadOnlyList<P2> Places, List<int[]> Quads) filled;
        try
        {
            filled = new RegionMesher(region, size, [.. known.Select(Flat)], [.. middle.Keys]).Run(middle, [.. middles.Select(Flat)], token);
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"{error.Message} See {Name(region.Area)}.", error);
        }
        var heights = new double[filled.Places.Count];
        for (int i = 0; i < given.Length; i++) heights[i] = plane.Height(positions[given[i]]);
        if (plane.Warp > EdgeNet.Tolerance) Spread(heights, given.Length, filled.Quads);
        var node = given.Concat(filled.Places.Skip(given.Length).Select((p, i) => Add(plane.From(p, heights[given.Length + i]), story))).ToArray();
        quads.AddRange(filled.Quads.Select(q => q.Select(i => node[i]).ToArray()));
    }

    // Heights of a warped area vary smoothly between its edges.
    private static void Spread(double[] heights, int fixedCount, List<int[]> quads)
    {
        for (int round = 0; round < 400; round++)
        {
            var sum = new double[heights.Length];
            var count = new int[heights.Length];
            foreach (var q in quads)
            for (int i = 0; i < 4; i++)
            {
                sum[q[i]] += heights[q[(i + 1) % 4]] + heights[q[(i + 3) % 4]];
                count[q[i]] += 2;
            }
            for (int i = fixedCount; i < heights.Length; i++) heights[i] = sum[i] / count[i];
        }
    }
}
