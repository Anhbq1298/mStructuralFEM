using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

public interface IBuildingSolver
{
    BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default);
}
