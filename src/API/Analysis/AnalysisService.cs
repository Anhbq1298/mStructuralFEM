using Structural.Analysis.AnalysisCases;
using Structural.Application.Sessions;

namespace Structural.Application.StructuralAPI;

public sealed class AnalysisService(Session session)
{
    public Task<VersionedStudy?> RunAnalysis(IBuildingSolver solver, IAnalysisCase analysis,
        CancellationToken token = default) => session.AnalyzeAsync(solver, analysis, token);
}
