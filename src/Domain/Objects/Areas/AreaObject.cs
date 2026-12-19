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
    public double MembraneScale { get; init; } = 1;
    public double BendingScale { get; init; } = 1;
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
}
