using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record LinearStaticCase(string Name, double Gravity = 1,
    ImmutableArray<JointLoad> Loads = default) : IAnalysisCase
{
    public AnalysisRequest Request() => new(Gravity: Gravity, Loads: Loads);
}
