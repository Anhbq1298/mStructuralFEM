using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Smallest and largest values of a list of results. Both are the same list when the result is a single state.</summary>
public sealed record ValueRange(ImmutableArray<double> Lower, ImmutableArray<double> Upper)
{
    public bool IsSingle => Lower == Upper;
}
