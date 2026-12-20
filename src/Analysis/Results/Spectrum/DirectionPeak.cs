using System.Collections.Immutable;

namespace Structural.Analysis.Results;

public record DirectionPeak(string Direction, double ParticipatingPercent, double ShearN, double AppliedScale,
    ImmutableArray<double> AbsoluteDisplacements, ImmutableArray<double> SignedAtPositiveShear);
