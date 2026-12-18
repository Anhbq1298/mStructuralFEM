using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

public sealed record CaseOutput(BuildingResult Response, DirectionPeak[]? Peaks = null)
{
    public ResultStore Results => Response.Store;
}
