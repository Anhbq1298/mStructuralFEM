namespace Structural.Analysis.AnalysisCases;

/// <summary>Loads whose axial forces change the stiffness of P-Delta cases. Cases that share one instance share its factor.</summary>
/// <param name="Tolerance">Largest change of the axial forces between two iterations, relative to the forces.</param>
/// <param name="Description">Patterns and factors, for messages.</param>
public sealed record Preload(AnalysisRequest Loads, double Tolerance, string Description);
