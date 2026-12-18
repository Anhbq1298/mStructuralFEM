using System.Collections.Immutable;
using Structural.Analysis.Results;

namespace Structural.Analysis.AnalysisCases;

public sealed record CaseBatch(ImmutableArray<IAnalysisCase> Cases, ImmutableArray<LoadCombination> Combinations);
