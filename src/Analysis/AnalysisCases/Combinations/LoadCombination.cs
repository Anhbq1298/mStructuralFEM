using System.Collections.Immutable;
using Structural.Analysis.Results;

namespace Structural.Analysis.AnalysisCases;

public sealed record LoadCombination(string Name, CombinationMethod Method, ImmutableArray<CaseTerm> Terms);
