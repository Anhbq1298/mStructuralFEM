namespace Structural.Analysis.AnalysisCases;

/// <summary>A case that did not run, and why.</summary>
public sealed record SkippedCase(string Name, string Reason);
