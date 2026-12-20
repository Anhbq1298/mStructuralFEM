using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

/// <summary>Two-point link input. Active links require a formulation before analysis.</summary>
public sealed record LinkObject([property: JsonPropertyOrder(2)] ObjectId Id, [property: JsonPropertyOrder(2)] string Label,
    [property: JsonPropertyOrder(2)] StoryId Story,
    [property: JsonPropertyOrder(1)] ObjectId I, [property: JsonPropertyOrder(1)] ObjectId J,
    string Property) : IStructuralObject
{
    [JsonPropertyOrder(2)]
    public ImmutableArray<string> Groups { get; init; } = [];
    [JsonPropertyOrder(2)]
    public int SourceLine { get; init; }
    [JsonPropertyOrder(2)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObjectMetadata? Metadata { get; init; }
}
