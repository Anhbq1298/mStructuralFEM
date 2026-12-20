namespace Structural.Analysis.AnalysisCases;

/// <summary>Drift of one story along X or Y as weighted displacements. Coefficient is -P/h in N/m.</summary>
internal sealed record DriftRow(int[] Dofs, double[] Weights, double Coefficient)
{
    public double Root => Math.Sqrt(-Coefficient);
}
