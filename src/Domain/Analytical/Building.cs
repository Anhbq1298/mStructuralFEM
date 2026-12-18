using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record Building(ImmutableArray<FloorNode> Nodes, ImmutableArray<Frame> Frames, ImmutableArray<WallTriangle> Panels, AnalysisInput? Input = null,
 [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<PhysicalObject> Members = default)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<RigidDiaphragm> Diaphragms { get; init; } = [];
}
