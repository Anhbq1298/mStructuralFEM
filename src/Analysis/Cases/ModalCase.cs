using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record ModalCase(string Name, int Modes, StabilityCheck Stability = StabilityCheck.None,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    /// <summary>Factor on the model weight in the static part of the result. Mode shapes do not depend on it.</summary>
    public double Gravity { get; init; } = 1;

    /// <summary>Elastic, or the stiffness of the P-Delta preset.</summary>
    public Tangent Stiffness { get; init; }

    /// <summary>Loads behind the Preload stiffness.</summary>
    public Preload? Preload { get; init; }

    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    public ImmutableArray<JointMovement> Movements { get; init; } = [];

    public AnalysisRequest Request() => Modes > 0 ? new(Modes, Stiffness, Stability, Gravity, Loads: Loads) { Preload = Preload, Frames = Frames, Movements = Movements } :
        throw new InvalidDataException("MS1603 A modal case needs a positive mode count.");
}
