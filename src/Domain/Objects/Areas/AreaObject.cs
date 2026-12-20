using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonConverter(typeof(AreaObjectConverter))]
public sealed record AreaObject(ObjectId Id, string Label, StoryId Story, ImmutableArray<ObjectId> Corners,
    ShellSectionId Section, AreaRole Role) : IStructuralObject
{
    public ImmutableArray<string> Groups { get; init; } = [];
    public int SourceLine { get; init; }
    public ObjectMetadata? Metadata { get; init; }
    public ShellModifiers Modifiers { get; init; } = ShellModifiers.One;
    public double? LocalAxisDegrees { get; init; }

    // Shortcuts that set the three related factors together.
    public double MembraneScale
    {
        get => Modifiers.F11;
        init => Modifiers = Modifiers with { F11 = value, F22 = value, F12 = value };
    }
    public double BendingScale
    {
        get => Modifiers.M11;
        init => Modifiers = Modifiers with { M11 = value, M22 = value, M12 = value };
    }
    public string? Diaphragm { get; init; }
    public string? Pier { get; init; }
    public string? Spandrel { get; init; }

    public bool IsWall => Role == AreaRole.Wall;

    public AreaAssignments Assignments => new(MembraneScale, BendingScale, Diaphragm, Pier, Spandrel);

    public static AreaObject Floor(ObjectId id, string label, StoryId story, ImmutableArray<ObjectId> corners,
        ShellSectionId section) => new(id, label, story, corners, section, AreaRole.Floor);

    public static AreaObject Wall(ObjectId id, string label, StoryId story, ImmutableArray<ObjectId> corners,
        ShellSectionId section, string? pier = null, string? spandrel = null) =>
        new(id, label, story, corners, section, AreaRole.Wall) { Pier = pier, Spandrel = spandrel };

    public static AreaObject Opening(ObjectId id, string label, StoryId story, ImmutableArray<ObjectId> corners) =>
        new(id, label, story, corners, default, AreaRole.Opening);
}
