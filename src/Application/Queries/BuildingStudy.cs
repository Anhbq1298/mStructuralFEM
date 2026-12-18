using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Interop;
using Structural.Core.Domain;

namespace Structural.Application.Queries;

public sealed class BuildingStudy(IBuildingSolver solver)
{
    public static Building Load(string path, CancellationToken token = default) =>
        path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase)
            ? NativeBuilding.Read(path, token) : BuildingText.Parse(File.ReadLines(path));

    public Study Read(string path, bool storyPDelta, int count = 6, CancellationToken token = default, bool stability = false) =>
        Read(path, CaseFactory.Study(count, storyPDelta ? Tangent.StoryMass : Tangent.Elastic,
            stability ? StabilityCheck.StorySway : StabilityCheck.None), token);

    public Study Read(string path, IAnalysisCase analysis, CancellationToken token = default)
    {
        var model = Load(path, token);
        var output = analysis.Execute(solver, model, token);
        return new(model, output.Response, analysis.Request().Stiffness == Tangent.StoryMass) { SpectrumPeaks = output.Peaks };
    }
}
