using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Architecture;

/// <summary>The real solver with something happening while it runs.</summary>
internal sealed class MeddlingSolver : IBuildingSolver
{
    private readonly BuildingAnalysis solver = new();

    public Action? Meanwhile { get; set; }

    public BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default)
    {
        Meanwhile?.Invoke();
        return solver.Solve(building, request, token);
    }
}
