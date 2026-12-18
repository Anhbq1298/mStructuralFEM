using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Interop;
namespace Structural.Application.Queries;

public sealed class BuildingStudy(IBuildingSolver solver)
{
    public Study Read(string path, bool storyPDelta, int count = 6, CancellationToken token = default, bool stability = false)
    {
        var model = path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase) ? NativeBuilding.Read(path, token) : BuildingText.Parse(File.ReadLines(path));
        return new(model, solver.Solve(model, count, token, storyPDelta, stability), storyPDelta);
    }
}
