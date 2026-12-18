namespace Structural.Analysis.Results;

public record DirectionPeak(string Direction, double ParticipatingPercent, double ShearN, double AppliedScale, double[] AbsoluteDisplacements, double[] SignedAtPositiveShear);
