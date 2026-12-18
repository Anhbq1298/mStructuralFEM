using Structural.Analysis.Results;

namespace Structural.Analysis.AnalysisCases;

public sealed record CombinedResponse(double[] U, double[] Reactions, double[] Base, ResultStore Results);
