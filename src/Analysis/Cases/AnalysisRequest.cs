using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record AnalysisRequest(int Modes = 0, Tangent Stiffness = Tangent.Elastic,
    StabilityCheck Stability = StabilityCheck.None, double Gravity = 1, ImmutableArray<JointLoad> Loads = default)
{
    /// <summary>Required by the Preload stiffness.</summary>
    public Preload? Preload { get; init; }

    /// <summary>Loads between the nodes of frame elements.</summary>
    public ImmutableArray<FrameLoad> Frames { get; init; } = [];

    /// <summary>Movements of restrained nodes.</summary>
    public ImmutableArray<JointMovement> Movements { get; init; } = [];
}
