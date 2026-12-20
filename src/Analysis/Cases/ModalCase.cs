using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record ModalCase(string Name, int Modes, StabilityCheck Stability = StabilityCheck.None,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    public ImmutableArray<JointMovement> Movements { get; init; } = [];

    public AnalysisRequest Request() => Modes > 0 ? new(Modes, Stability: Stability, Loads: Loads) { Frames = Frames, Movements = Movements } :
        throw new InvalidDataException("MS1603 A modal case needs a positive mode count.");
}
