using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Verification;

/// <summary>Builds small models from coordinates. Joints at the same place are shared. Units are N and m.</summary>
internal sealed class MeshModel
{
    private readonly List<PointObject> points = [];
    private readonly List<FrameObject> frames = [];
    private readonly List<AreaObject> areas = [];
    private readonly Definitions definitions;
    private int next;

    public const double E = 3e10;
    public const double Weight = 25000;

    public MeshModel(double size = 1, double nu = 0.2, double thickness = 0.2, params double[] levels)
    {
        var start = GridTemplate.Create([6], [6], 1, 3);
        var concrete = start.Definitions.Materials[0] with { Id = new("M"), E = E, Nu = nu, WeightDensity = Weight, MassDensity = Weight / 9.80665 };
        double[] stories = [0, .. levels.Length == 0 ? [3d] : levels];
        definitions = start.Definitions with
        {
            Materials = [concrete],
            FrameSections = [new RectangleSection(new("F"), concrete.Id, 0.3, 0.5)],
            ShellSections = [new WallSection(new("W"), concrete.Id, thickness, ShellModelingType.ShellThin), new SlabSection(new("S"), concrete.Id, thickness, ShellModelingType.ShellThin),
                new SlabSection(new("D"), concrete.Id, thickness, ShellModelingType.Membrane), new WallSection(new("P"), concrete.Id, thickness, ShellModelingType.Membrane)],
            Stories = [.. stories.Select((z, i) => new StoryDefinition(new($"L{i}"), z, i == 0 ? 0 : z - stories[i - 1]))],
            Grids = default,
            Mesh = new(size)
        };
        Base = start;
    }

    private PhysicalModel Base { get; }

    private StoryId StoryOf(double z) => definitions.Stories.Where(s => s.Elevation >= z - 1e-9).DefaultIfEmpty(definitions.Stories[^1]).MinBy(s => s.Elevation)!.Id;

    private ObjectId Id() => new(new Guid(++next, 7, 7, 1, 2, 3, 4, 5, 6, 7, 8));

    public ObjectId Joint(V3 p, Restraint restraints = default)
    {
        int at = points.FindIndex(x => (x.Position - p).Length() < 1e-6);
        if (at < 0)
        {
            points.Add(new(Id(), $"J{points.Count + 1}", StoryOf(p.Z), p, restraints));
            return points[^1].Id;
        }
        points[at] = points[at] with { Restraints = points[at].Restraints | restraints };
        return points[at].Id;
    }

    public MeshModel Line(V3 a, V3 b, Func<FrameObject, FrameObject>? change = null)
    {
        var frame = new FrameObject(Id(), $"M{frames.Count + 1}", StoryOf(Math.Max(a.Z, b.Z)), Joint(a), Joint(b), new("F"));
        frames.Add(change?.Invoke(frame) ?? frame);
        return this;
    }

    public MeshModel Floor(string section, params V3[] corners) => Area(AreaRole.Floor, section, corners);

    public MeshModel Wall(string section, params V3[] corners) => Area(AreaRole.Wall, section, corners);

    public MeshModel Opening(params V3[] corners) => Area(AreaRole.Opening, "", corners);

    private MeshModel Area(AreaRole role, string section, V3[] corners)
    {
        areas.Add(new(Id(), $"{role.ToString()[0]}{areas.Count + 1}", StoryOf(corners.Max(c => c.Z)), [.. corners.Select(c => Joint(c))],
            role == AreaRole.Opening ? default : new(section), role));
        return this;
    }

    public MeshModel Rigid(string name)
    {
        areas[^1] = areas[^1] with { Diaphragm = name };
        return this;
    }

    public PhysicalModel Build() => Base with { Points = [.. points], Frames = [.. frames], Areas = [.. areas], Links = [], Definitions = definitions };
}
