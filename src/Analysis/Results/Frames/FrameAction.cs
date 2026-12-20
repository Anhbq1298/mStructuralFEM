using System.Collections.Immutable;

namespace Structural.Analysis.Results;

public record FrameAction(string Member, ImmutableArray<double> Local);
