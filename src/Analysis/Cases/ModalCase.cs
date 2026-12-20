using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record ModalCase(string Name, int Modes, StabilityCheck Stability = StabilityCheck.None,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    /// <summary>Factor on the model weight in the static part of the result. Mode shapes do not depend on it.</summary>
    public double Gravity { get; init; } = 1;

    /// <summary>Elastic, or softened by the story weight for the P-Delta preset based on mass.</summary>
    public Tangent Stiffness { get; init; }

    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    public ImmutableArray<JointMovement> Movements { get; init; } = [];

    public AnalysisRequest Request() => Modes > 0 ? new(Modes, Stiffness, Stability, Gravity, Loads: Loads) { Frames = Frames, Movements = Movements } :
        throw new InvalidDataException("MS1603 A modal case needs a positive mode count.");
}
