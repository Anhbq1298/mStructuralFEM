using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Interop;
using Structural.Core.Domain;

namespace Structural.Application.Queries;

public sealed class BuildingStudy(IBuildingSolver solver)
{
    private static readonly BuildingReader Reader = new();
    private readonly StudyQuery query = new(Reader, solver);

    public static Building Load(string path, CancellationToken token = default) => Reader.Load(path, token);

    public Study Read(string path, bool storyPDelta, int count = 6, CancellationToken token = default, bool stability = false) =>
        query.Read(path, model => CaseFactory.Study(model, count, storyPDelta ? Tangent.StoryMass : Tangent.Elastic,
            stability ? StabilityCheck.StorySway : StabilityCheck.None), token);

    public Study Read(string path, IAnalysisCase analysis, CancellationToken token = default) =>
        query.Read(path, analysis, token);
}
