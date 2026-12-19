using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record FrameObject([property: JsonPropertyOrder(2)] ObjectId Id, [property: JsonPropertyOrder(2)] string Label,
    [property: JsonPropertyOrder(2)] StoryId Story,
    [property: JsonPropertyOrder(1)] ObjectId I, [property: JsonPropertyOrder(1)] ObjectId J,
    FrameSectionId Section, FrameRole? RoleOverride = null, FrameFactors? Factors = null)
    : IStructuralObject
{
    [JsonPropertyOrder(2)]
    public ImmutableArray<string> Groups { get; init; } = [];
    [JsonPropertyOrder(2)]
    public int SourceLine { get; init; }
    [JsonPropertyOrder(2)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ObjectMetadata? Metadata { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FrameAssignments? Assignments { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? MassModifier { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? WeightModifier { get; init; }

    public double Length(IReadOnlyDictionary<ObjectId, PointObject> points) =>
        (points[J].Position - points[I].Position).Length();

    public FrameRole Role(IReadOnlyDictionary<ObjectId, PointObject> points)
    {
        if (!points.TryGetValue(I, out var start) || !points.TryGetValue(J, out var end))
        {
            throw new InvalidDataException($"MS1202 Frame {Label} has unresolved endpoints.");
        }
        var axis = (end.Position - start.Position).Unit();
        if (RoleOverride is { } role)
        {
            return role;
        }
        if (Conventions.IsVertical(axis))
        {
            return FrameRole.Column;
        }
        return Math.Abs(axis.Z) <= Conventions.HorizontalSineTolerance ? FrameRole.Beam : FrameRole.Brace;
    }
}
