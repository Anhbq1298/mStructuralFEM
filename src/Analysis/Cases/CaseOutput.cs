using Structural.Analysis.Results;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record CaseOutput(BuildingResult Response, ImmutableArray<DirectionPeak>? Peaks = null)
{
    public ResultStore Results => Response.Store;
}
