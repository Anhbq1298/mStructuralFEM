using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

public sealed record ResponseSpectrumCase(string Name, int Modes, Spectrum Function,
    Tangent Stiffness = Tangent.Elastic, StabilityCheck Stability = StabilityCheck.None) : IAnalysisCase
{
    public AnalysisRequest Request() => Modes > 0 && Function != null ? new(Modes, Stiffness, Stability) :
        throw new InvalidDataException("MS1603 A spectrum case needs modes and a spectrum.");

    public CaseOutput Execute(IBuildingSolver solver, Building building, CancellationToken token)
    {
        var response = solver.Solve(building, Request(), token);
        return new(response, ResponseSpectrum.Analyze(response, Function, token));
    }
}
