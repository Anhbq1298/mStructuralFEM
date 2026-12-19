using System.Collections.Immutable;

namespace Structural.Analysis.Results;

public record Mode(double Period, ImmutableArray<double> Participation, double Residual, ImmutableArray<double> Shape);
