using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Relates the objects of the model to its analytical nodes and elements.</summary>
/// <param name="owners">Elements of each object: frames for a frame, and quads with an automatic mesh or triangles without one for an area.</param>
/// <param name="rigid">Nodes of each rigid floor.</param>
internal sealed class CompiledMesh(PhysicalModel model, IReadOnlyList<FloorNode> nodes, IReadOnlyList<Frame> frames, IReadOnlyList<WallTriangle> panels,
    IReadOnlyList<ShellQuad> quads, IReadOnlyDictionary<ObjectId, List<int>> owners, MeshTopology? topology, IReadOnlyList<List<int>> rigid)
{
    private readonly Dictionary<ObjectId, int> joints = model.Points.Select((p, i) => (p.Id, i)).ToDictionary(p => p.Id, p => p.i);
    private readonly Dictionary<ObjectId, V3> points = model.Points.ToDictionary(p => p.Id, p => p.Position);

    public IReadOnlyList<FloorNode> Nodes => nodes;
    public IReadOnlyList<Frame> Frames => frames;

    public int Joint(ObjectId point) => joints[point];

    public (int I, int J, double Length) Frame(int element) =>
        (frames[element].I, frames[element].J, (nodes[frames[element].J].Position - nodes[frames[element].I].Position).Length());

    public IEnumerable<int> Elements(FrameObject frame) => owners[frame.Id];

    /// <summary>Corners of the shell elements of an area.</summary>
    public IEnumerable<int[]> Cells(AreaObject area) => !owners.TryGetValue(area.Id, out var cells) ? [] : topology != null
        ? cells.Select(i => quads[i]).Select(q => new[] { q.I, q.J, q.K, q.L })
        : cells.Select(i => panels[i]).Select(p => new[] { p.I, p.J, p.K });

    /// <summary>Part of the area that each node carries of a uniform load.</summary>
    public IEnumerable<(int Node, double Area)> Shares(AreaObject area)
    {
        bool meshed = false;
        foreach (var cell in Cells(area))
        {
            meshed = true;
            double[] shares = cell.Length == 4 ? Quad(cell) : [.. Enumerable.Repeat(Triangle(cell), 3)];
            for (int i = 0; i < cell.Length; i++) yield return (cell[i], shares[i]);
        }
        if (meshed) yield break;
        // A floor without elements. The signs of a fan keep the total and the centre for any outline.
        var normal = AreaOutline.Normal([.. area.Corners.Select(c => points[c])]).Unit();
        for (int i = 1; i < area.Corners.Length - 1; i++)
        {
            ObjectId[] fan = [area.Corners[0], area.Corners[i], area.Corners[i + 1]];
            double share = (points[fan[1]] - points[fan[0]]).Cross(points[fan[2]] - points[fan[0]]).Dot(normal) / 6;
            foreach (var corner in fan) yield return (joints[corner], share);
        }
    }

    /// <summary>Area under the bilinear shape function of each corner.</summary>
    public double[] Quad(int[] corners)
    {
        V3 P(int i) => nodes[corners[i % 4]].Position;
        double Corner(int i) => (P(i + 1) - P(i)).Cross(P(i + 3) - P(i)).Length() / 4;
        double[] det = [Corner(0), Corner(1), Corner(2), Corner(3)];
        return [.. Enumerable.Range(0, 4).Select(i => (4 * det[i] + 2 * det[(i + 1) % 4] + det[(i + 2) % 4] + 2 * det[(i + 3) % 4]) / 9)];
    }

    private double Triangle(int[] c) => (nodes[c[1]].Position - nodes[c[0]].Position).Cross(nodes[c[2]].Position - nodes[c[0]].Position).Length() / 6;

    /// <summary>Mesh nodes that follow a supported joint, with their share of its movement.</summary>
    public IEnumerable<HeldNode> Held(int joint) => topology?.Held.Where(h => h.Joint == joint) ?? [];

    /// <summary>Nodes in the plane of a floor, its edges included and its openings not.</summary>
    public static IEnumerable<int> On(AreaPlane plane, IReadOnlyList<FloorNode> nodes) => Enumerable.Range(0, nodes.Count)
        .Where(i => Math.Abs(plane.Height(nodes[i].Position)) <= EdgeNet.Tolerance && plane.Holds(plane.To(nodes[i].Position)));

    /// <summary>Every node that moves with a diaphragm on one story.</summary>
    public int[] Diaphragm(string name, StoryId story, AreaObject[] floors)
    {
        var found = model.Points.Where(p => p.Diaphragm == name && p.Story == story).Select(p => joints[p.Id])
            .Concat(floors.SelectMany(f => f.Corners).Select(c => joints[c])).ToHashSet();
        if (found.Count == 0) return [];
        if (rigid.FirstOrDefault(r => r.Contains(found.First())) is { } whole && found.All(whole.Contains)) return [.. whole.Order()];
        foreach (var floor in floors) found.UnionWith(On(Plane(floor), nodes));
        return [.. found.Order()];
    }

    /// <summary>Centre of the floors without their openings.</summary>
    public (double X, double Y) Centre(AreaObject[] floors)
    {
        double size = 0, x = 0, y = 0;
        foreach (var plane in floors.Select(Plane))
        {
            var centre = plane.Centre;
            size += plane.Area;
            x += plane.Area * centre.X;
            y += plane.Area * centre.Y;
        }
        return (x / size, y / size);
    }

    private AreaPlane Plane(AreaObject floor) => topology?.Planes[model.Areas.IndexOf(floor)] ?? new AreaPlane([.. floor.Corners.Select(c => points[c])]);
}
