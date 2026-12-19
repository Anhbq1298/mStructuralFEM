using Structural.Analysis.Results;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Lowest gravity factor that makes the elastic structure sway, by power iteration on the story drifts.</summary>
internal static class SwayStability
{
    public static StoryStability Solve(DofMap dofs, DriftRow[] drifts, ILinearFactor elastic, CancellationToken token)
    {
        var rng = new Random(145);
        double[] q = [.. drifts.Select(_ => rng.NextDouble() - .5)];
        for (int it = 0; it < 500; it++)
        {
            token.ThrowIfCancellationRequested();
            double norm = Math.Sqrt(q.Sum(x => x * x));
            if (!(norm > 0 && double.IsFinite(norm))) throw new ArithmeticException("No active story drift.");
            var load = new double[dofs.Size];
            for (int i = 0; i < q.Length; i++)
            {
                q[i] /= norm;
                foreach (var (index, value) in dofs.Row(drifts[i].Dofs, drifts[i].Weights, drifts[i].Root)) load[index] += value * q[i];
            }
            var shape = dofs.Expand(elastic.Solve(load));
            double[] y = [.. drifts.Select(d => d.Root * d.Dofs.Select((id, i) => d.Weights[i] * shape[id]).Sum())];
            double mu = q.Zip(y, (x, z) => x * z).Sum();
            double error = Math.Sqrt(q.Zip(y, (x, z) => Math.Pow(z - mu * x, 2)).Sum()) / mu;
            if (mu > 0 && error < 1e-9) return new(1 / mu, [.. shape], error);
            q = y;
        }
        throw new ArithmeticException("Story stability did not converge.");
    }
}
