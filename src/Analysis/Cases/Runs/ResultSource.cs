namespace Structural.Analysis.AnalysisCases;

/// <summary>A case or a combination of a run. The two kinds may share a name.</summary>
public sealed record ResultSource(string Name, bool IsCombination = false);
