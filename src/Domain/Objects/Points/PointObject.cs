using Structural.Core.Diagnostics;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record PointObject(ObjectId Id, string Label, StoryId Story, V3 Position,
    Restraint Restraints = Restraint.Free) : StructuralObject(Id, Label, Story)
{
    [JsonIgnore]
    public PointAssignments Assignments => new(Restraints, Diaphragm);

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Diaphragm { get; init; }
}
