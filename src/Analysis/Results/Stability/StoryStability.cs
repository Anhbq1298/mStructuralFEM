using System.Collections.Immutable;

namespace Structural.Analysis.Results;

public record StoryStability(double GravityFactor, ImmutableArray<double> Shape, double Residual);
