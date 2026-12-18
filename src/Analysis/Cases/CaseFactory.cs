using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

public static class CaseFactory
{
    public static IAnalysisCase Study(int modes, Tangent tangent, StabilityCheck check = StabilityCheck.None) =>
        tangent switch
        {
            Tangent.StoryMass => new PDeltaCase("PDelta", modes, check),
            Tangent.Elastic when modes == 0 && check == StabilityCheck.None => new LinearStaticCase("Gravity"),
            Tangent.Elastic when modes == 0 => new SwayCase(check),
            Tangent.Elastic => new ModalCase("Modal", modes, check),
            _ => throw new InvalidDataException("MS1603 Unknown stiffness.")
        };

    private sealed record SwayCase(StabilityCheck Check) : IAnalysisCase
    {
        public string Name => "Sway";
        public AnalysisRequest Request() => new(Stability: Check);
    }
}
