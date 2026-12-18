using Structural.Analysis.Results;

namespace Structural.Analysis.AnalysisCases;

public sealed record ModalCase(string Name, int Modes, StabilityCheck Stability = StabilityCheck.None) : IAnalysisCase
{
    public AnalysisRequest Request() => Modes > 0 ? new(Modes, Stability: Stability) :
        throw new InvalidDataException("MS1603 A modal case needs a positive mode count.");
}
