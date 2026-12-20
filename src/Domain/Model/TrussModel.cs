using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Builds a model of axial members from joints and bars.</summary>
public static class TrussModel
{
    public readonly record struct Joint(string Label, V3 Position, Restraint Restraints = Restraint.Free, V3 Force = default);
    public readonly record struct Bar(string Label, string I, string J, double Area, double E);

    /// <summary>A pyramid of four bars on a base of 6 m by 4 m, loaded by 120 kN at its top.</summary>
    public static PhysicalModel Example()
    {
        const Restraint held = Restraint.U1 | Restraint.U2 | Restraint.U3;
        return Create([new("1", default, held), new("2", new(6, 0, 0), held), new("3", new(6, 4, 0), held), new("4", new(0, 4, 0), held),
            new("5", new(3, 2, 3), Force: new(0, 0, -120000))],
            [.. Enumerable.Range(1, 4).Select(i => new Bar($"B{i}", $"{i}", "5", 0.002, 200e9))]);
    }

    /// <summary>Bars have no weight. The loads are in the gravity pattern.</summary>
    public static PhysicalModel Create(ImmutableArray<Joint> joints, ImmutableArray<Bar> bars)
    {
        if (joints.IsDefaultOrEmpty || bars.IsDefault) throw new InvalidDataException("MS1200 A truss needs joints and a list of bars.");
        double bottom = joints.Min(j => j.Position.Z);
        double top = joints.Max(j => j.Position.Z);
        var ground = new StoryDefinition(new("Base"), bottom, 0);
        var stories = top > bottom ? [ground, new(new("Top"), top, top - bottom)] : ImmutableArray.Create(ground);
        var materials = new Dictionary<double, Material>();
        var sections = new Dictionary<(double, double), FrameSection>();
        foreach (var (_, _, _, area, e) in bars)
        {
            if (!materials.TryGetValue(e, out var material))
            {
                materials.Add(e, material = new(new(FormattableString.Invariant($"E {e / 1e9:R} GPa")), MaterialKind.Other, e, 0.3, 0, 0));
            }
            sections.TryAdd((area, e), new GeneralSection(new(FormattableString.Invariant($"Bar {area * 1e4:R} cm2, {material.Id.Value}")), material.Id, area, 0, 0, 0, 0, 0)
            {
                Behavior = FrameBehavior.Truss
            });
        }
        StoryId Story(double z) => stories[z > bottom ? ^1 : 0].Id;
        var points = joints.Select(j => new PointObject(ObjectId.New(), j.Label, Story(j.Position.Z), j.Position, j.Restraints)).ToImmutableArray();
        var byLabel = new Dictionary<string, PointObject>();
        foreach (var p in points)
        {
            if (!byLabel.TryAdd(p.Label, p)) throw new InvalidDataException($"MS1200 Repeated joint {p.Label}.");
        }
        PointObject At(string label) => byLabel.GetValueOrDefault(label) ?? throw new InvalidDataException($"MS1202 Unknown joint {label}.");
        var frames = bars.Select(b => new FrameObject(ObjectId.New(), b.Label, Story(Math.Max(At(b.I).Position.Z, At(b.J).Position.Z)),
            At(b.I).Id, At(b.J).Id, sections[(b.Area, b.E)].Id)).ToImmutableArray();
        var pattern = new LoadPattern(new("LOAD"), LoadPatternType.Other, 1);
        var forces = joints.Zip(points).Where(x => x.First.Force != default).Select(x => new PointForce(ObjectId.New(), x.Second.Id, pattern.Id, x.First.Force)).ToImmutableArray();
        var model = new PhysicalModel(DocVersion.New(), new([.. materials.Values], [.. sections.Values], [], stories, [pattern], new("Self mass")),
            pattern.Id, points, frames, [])
        {
            Loads = forces.IsEmpty ? null : new() { PointForces = forces }
        };
        model.Validate().ThrowIfInvalid();
        return model;
    }
}
