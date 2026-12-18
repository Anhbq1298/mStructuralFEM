using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record AnalysisRequest(int Modes = 0, Tangent Stiffness = Tangent.Elastic,
    StabilityCheck Stability = StabilityCheck.None, double Gravity = 1, ImmutableArray<JointLoad> Loads = default);
