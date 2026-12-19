using Structural.Analysis.AnalysisCases;
using Structural.Application.Sessions;

namespace Structural.Application.StructuralAPI;

public sealed class AnalysisService(Session session)
{
    public Task<VersionedStudy?> RunAnalysis(IBuildingSolver solver, IAnalysisCase analysis,
        CancellationToken token = default) => session.AnalyzeAsync(solver, analysis, token);

    /// <summary>Runs the gravity pattern, with modes or story P-Delta on request.</summary>
    public Task<VersionedStudy?> RunGravity(IBuildingSolver solver, int modes, bool storyPDelta, CancellationToken token = default) =>
        session.AnalyzeAsync(solver, modes, storyPDelta, token);

    /// <summary>Runs a load case of the model by name. Linear static cases are supported.</summary>
    public Task<VersionedStudy?> RunCase(IBuildingSolver solver, string name, CancellationToken token = default) =>
        session.AnalyzeAsync(solver, name, token);
}
