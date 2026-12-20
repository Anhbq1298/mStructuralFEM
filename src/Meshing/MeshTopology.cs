using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Elements of an automatic mesh. Node numbers start with the joints of the model, in their order.</summary>
internal sealed record MeshTopology(IReadOnlyList<(V3 Position, string Story, Restraint Restraints)> Added, IReadOnlyList<int[]> Frames,
    IReadOnlyList<List<int[]>> Areas, IReadOnlyList<AreaPlane?> Planes, IReadOnlyList<HeldNode> Held, MeshReport Report);
