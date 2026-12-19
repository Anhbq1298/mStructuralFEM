using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record ResponseSpectrumOptions(string ModalCase, ImmutableArray<SpectrumCaseLoad> Spectra, double DampingRatio,
    ModalCombination Modal = ModalCombination.CQC, DirectionalCombination Directional = DirectionalCombination.SRSS,
    double OrthogonalFactor = 1, double EccentricityRatio = 0) : ICaseOptions;
