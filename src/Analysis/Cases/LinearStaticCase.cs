using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record LinearStaticCase(string Name, double Gravity = 1,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    /// <summary>Elastic, or softened by the story weight for the P-Delta preset based on mass.</summary>
    public Tangent Stiffness { get; init; }

    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    public ImmutableArray<JointMovement> Movements { get; init; } = [];

    public AnalysisRequest Request() => new(Stiffness: Stiffness, Gravity: Gravity, Loads: Loads) { Frames = Frames, Movements = Movements };
}
