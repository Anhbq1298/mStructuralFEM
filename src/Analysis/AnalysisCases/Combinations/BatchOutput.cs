using System.Collections.Immutable;
using Structural.Analysis.Results;

namespace Structural.Analysis.AnalysisCases;

public sealed record BatchOutput(ImmutableDictionary<string, CaseOutput> Cases, ImmutableDictionary<string, Bounds> Combinations)
{
    public string Status => "Preview";
}
