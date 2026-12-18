using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record PhysicalObject(string Label, string Story, string Type, string Section, ImmutableArray<int> Joints, ImmutableArray<int> ElementIndices, int SourceLine)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public FrameRole? RoleOverride { get; init; }
}
