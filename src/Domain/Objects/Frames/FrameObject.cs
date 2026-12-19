using Structural.Core.Diagnostics;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record FrameObject(ObjectId Id, string Label, StoryId Story, ObjectId I, ObjectId J,
    FrameSectionId Section, FrameRole? RoleOverride = null, FrameFactors? Factors = null)
    : LineObject(Id, Label, Story, I, J)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FrameAssignments? Assignments { get; init; }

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
