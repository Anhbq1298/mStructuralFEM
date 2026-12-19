using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record PointObject([property: JsonPropertyOrder(2)] ObjectId Id, [property: JsonPropertyOrder(2)] string Label,
    [property: JsonPropertyOrder(2)] StoryId Story, V3 Position,
    Restraint Restraints = Restraint.Free) : IStructuralObject
{
    [JsonPropertyOrder(2)]
    public ImmutableArray<string> Groups { get; init; } = [];
    [JsonPropertyOrder(2)]
    public int SourceLine { get; init; }
    [JsonPropertyOrder(2)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObjectMetadata? Metadata { get; init; }

    [JsonIgnore]
    public PointAssignments Assignments => new(Restraints, Diaphragm, Springs, Mass);

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Diaphragm { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PointSprings? Springs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PointMass? Mass { get; init; }
}
