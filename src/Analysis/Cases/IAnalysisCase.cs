using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Text.Json.Serialization;

namespace Structural.Analysis.AnalysisCases;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "Type")]
[JsonDerivedType(typeof(LinearStaticCase), "LinearStatic")]
[JsonDerivedType(typeof(ModalCase), "Modal")]
[JsonDerivedType(typeof(PDeltaCase), "PDelta")]
[JsonDerivedType(typeof(ResponseSpectrumCase), "ResponseSpectrum")]
public interface IAnalysisCase
{
    string Name { get; }
    AnalysisRequest Request();
    CaseOutput Execute(IBuildingSolver solver, Building building, CancellationToken token) =>
        new(solver.Solve(building, Request(), token));
}
