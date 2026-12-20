using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public interface IBuildingSolver
{
    BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default);

    /// <summary>Solves several requests on one model. A solver may share its stiffness factor between them.</summary>
    ImmutableArray<BuildingResult> SolveAll(Building building, ImmutableArray<AnalysisRequest> requests, CancellationToken token = default) =>
        [.. requests.Select(r => Solve(building, r, token))];
}
