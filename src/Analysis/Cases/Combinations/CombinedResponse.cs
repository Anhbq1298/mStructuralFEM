using Structural.Analysis.Results;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

public sealed record CombinedResponse(ImmutableArray<double> U, ImmutableArray<double> Reactions, ImmutableArray<double> Base, ResultStore Results);
