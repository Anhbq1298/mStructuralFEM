using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Application.Queries;

public sealed class StudyQuery(IBuildingReader reader, IBuildingSolver solver)
{
    public Study Read(string path, IAnalysisCase analysis, CancellationToken token = default) =>
        Run(reader.Load(path, token), analysis, solver, token);

    /// <summary>Reads a model and runs the case chosen for it.</summary>
    public Study Read(string path, Func<Building, IAnalysisCase> choose, CancellationToken token = default)
    {
        var model = reader.Load(path, token);
        return Run(model, choose(model), solver, token);
    }

    internal static Study Run(Building model, IAnalysisCase analysis, IBuildingSolver solver, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(analysis);
        if (string.IsNullOrWhiteSpace(analysis.Name))
        {
            throw new InvalidDataException("MS1603 Supply a case name.");
        }
        var output = analysis.Execute(solver, model, token);
        return new(model, output.Response, analysis.Request().Stiffness == Tangent.StoryMass)
        {
            SpectrumPeaks = output.Peaks
        };
    }
}
