using Structural.Analysis.Results;

namespace Structural.Analysis.AnalysisCases;

public sealed record Bounds(CombinedResponse Lower, CombinedResponse Upper);
