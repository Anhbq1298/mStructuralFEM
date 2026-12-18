using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonDerivedType(typeof(FloorObject), "Floor")]
[JsonDerivedType(typeof(WallObject), "Wall")]
public abstract record AreaObject(ObjectId Id, string Label, StoryId Story, ImmutableArray<ObjectId> Corners,
    ShellSectionId Section) : StructuralObject(Id, Label, Story)
{
    [JsonIgnore]
    public AreaAssignments Assignments => new(MembraneScale, BendingScale,
        (this as FloorObject)?.Diaphragm, (this as WallObject)?.Pier, (this as WallObject)?.Spandrel);

    public double MembraneScale { get; init; } = 1;
    public double BendingScale { get; init; } = 1;
}
