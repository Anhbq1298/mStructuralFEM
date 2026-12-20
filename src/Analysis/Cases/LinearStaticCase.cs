using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record LinearStaticCase(string Name, double Gravity = 1,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    public ImmutableArray<JointMovement> Movements { get; init; } = [];

    public AnalysisRequest Request() => new(Gravity: Gravity, Loads: Loads) { Frames = Frames, Movements = Movements };
}
