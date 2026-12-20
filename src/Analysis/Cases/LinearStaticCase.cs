using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record LinearStaticCase(string Name, double Gravity = 1,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    /// <summary>Elastic, or the stiffness of the P-Delta preset.</summary>
    public Tangent Stiffness { get; init; }

    /// <summary>Loads behind the Preload stiffness.</summary>
    public Preload? Preload { get; init; }

    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    public ImmutableArray<JointMovement> Movements { get; init; } = [];

    public AnalysisRequest Request() => new(Stiffness: Stiffness, Gravity: Gravity, Loads: Loads) { Preload = Preload, Frames = Frames, Movements = Movements };
}
