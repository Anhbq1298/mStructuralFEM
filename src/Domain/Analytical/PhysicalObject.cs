using Structural.Core.Diagnostics;
using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record PhysicalObject(string Label, string Story, string Type, string Section, ImmutableArray<int> Joints, ImmutableArray<int> ElementIndices, int SourceLine)
{
    /// <summary>The object of the physical document. Files of prepared models do not hold it, so the compiler sets it.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ObjectId? Id { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public FrameRole? RoleOverride { get; init; }
}
