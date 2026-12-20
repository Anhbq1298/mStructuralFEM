namespace Structural.Analysis.AnalysisCases;

/// <summary>Displacements, support reactions and their resultant about the origin. Residual is the largest unbalanced force.</summary>
internal sealed record StaticSolution(double[] Displacement, double[] Reactions, double[] Base, double Residual);
