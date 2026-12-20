using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record Building(ImmutableArray<FloorNode> Nodes, ImmutableArray<Frame> Frames, ImmutableArray<WallTriangle> Panels, AnalysisInput? Input = null,
 [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<PhysicalObject> Members = default)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<RigidDiaphragm> Diaphragms { get; init; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<ShellQuad> Quads { get; init; } = [];

    /// <summary>Elements of any other kind. The element catalog must know their types.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<IAnalyticalElement> Others { get; init; } = [];

    /// <summary>Loads of every pattern. The weights of the model are those of the gravity pattern, which comes first.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<PatternLoads> Patterns { get; init; } = [];

    /// <summary>Mass beside the lateral mass of the elements.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<JointMass> JointMasses { get; init; } = [];
    /// <summary>Own weight of frames along their length, for one unit of gravity. The nodal weights hold it like WeightSpans.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<FrameLoad> OwnSpans { get; init; } = [];
    /// <summary>Floor weight on frames for one unit of gravity. The nodal weights hold the same loads as if each span were simply supported.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<FrameLoad> WeightSpans { get; init; } = [];
    /// <summary>Every element in assembly order: frames, triangles, quads and the rest.</summary>
    public IEnumerable<IAnalyticalElement> Elements() => Frames.Cast<IAnalyticalElement>().Concat(Panels).Concat(Quads).Concat(Others);

    /// <summary>Corners and section of a shell element. Physical objects number the triangles first and then the quads.</summary>
    public (int[] Corners, string Section)? Surface(int index) => index < Panels.Length
        ? Panels[index] is { } t ? ([t.I, t.J, t.K], t.Section) : null
        : Quads[index - Panels.Length] is { } q ? ([q.I, q.J, q.K, q.L], q.Section) : null;
}
