using Structural.Analysis.Results;
namespace Structural.Analysis.AnalysisCases;

public record Spectrum(double[] Periods, double[] Acceleration, double Damping, double Scale, string Combination, double MinimumBaseShearN = 0);
