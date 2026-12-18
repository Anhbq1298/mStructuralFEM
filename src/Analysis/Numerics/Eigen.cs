namespace Structural.Core.Numerics;

public record Eigenpair(double Lambda, double[] Vector);
public static class Eigen
{
    static double Dot(double[] x, double[] y)
    {
        double sum = 0; for (int i = 0; i < x.Length; i++) sum += x[i] * y[i]; return sum;
    }
    // Block inverse iteration on sqrt(M) K^-1 sqrt(M), with a bounded Ritz projection.
    public static Eigenpair[] Lowest(ILinearFactor factor, double[] mass, int count, CancellationToken token = default)
    {
        int active = mass.Count(x => x > 0);
        if (count < 1 || count > Math.Min(32, active) || mass.Any(x => x < 0 || !double.IsFinite(x))) throw new ArgumentException("Require 1–32 modes within active mass rank.");
        int n = mass.Length, b = Math.Min(active, Math.Max(16, 2 * count + 8));
        var root = mass.Select(Math.Sqrt).ToArray();
        double[] Weight(double[] v) => v.Select((x, i) => x * root[i]).ToArray();
        var rng = new Random(85);
        var q = Enumerable.Range(0, b).Select(_ => mass.Select(x => x > 0 ? rng.NextDouble() - .5 : 0).ToArray()).ToArray();
        for (int iteration = 0; iteration < 100; iteration++)
        {
            token.ThrowIfCancellationRequested();
            for (int j = 0; j < b; j++)
            {
                for (int pass = 0; pass < 2; pass++)
                    for (int k = 0; k < j; k++)
                    {
                        double a = Dot(q[j], q[k]);
                        for (int i = 0; i < n; i++) q[j][i] -= a * q[k][i];
                    }
                double norm = Math.Sqrt(Dot(q[j], q[j]));
                if (!(norm > 0 && double.IsFinite(norm))) throw new ArithmeticException("Dependent modal subspace.");
                for (int i = 0; i < n; i++) q[j][i] /= norm;
            }
            var y = q.Select(x => Weight(factor.Solve(Weight(x)))).ToArray();
            var h = new double[b, b];
            for (int j = 0; j < b; j++) for (int k = 0; k <= j; k++) h[j, k] = h[k, j] = Dot(q[j], y[k]);
            var vectors = Jacobi(h);
            var modes = new List<Eigenpair>();
            foreach (int k in Enumerable.Range(0, b).OrderByDescending(k => h[k, k]).Take(count))
            {
                double mu = h[k, k];
                if (!(mu > 0)) throw new ArithmeticException("Nonpositive modal flexibility.");
                var v = new double[n];
                for (int j = 0; j < b; j++) for (int i = 0; i < n; i++) v[i] += vectors[j, k] * q[j][i];
                var shape = factor.Solve(Weight(v));
                var diff = Weight(shape);
                for (int i = 0; i < n; i++) { diff[i] -= mu * v[i]; shape[i] /= mu; }
                if (!(Math.Sqrt(Dot(diff, diff)) <= 1e-10 * mu)) break;
                modes.Add(new(1 / mu, shape));
            }
            if (modes.Count == count) return modes.ToArray();
            q = y;
        }
        throw new ArithmeticException("Modal iteration did not converge.");
    }
    static double[,] Jacobi(double[,] h)
    {
        int n = h.GetLength(0); var v = new double[n, n];
        for (int j = 0; j < n; j++) v[j, j] = 1;
        for (int sweep = 0; sweep < 80; sweep++)
        {
            bool done = true;
            for (int p = 0; p < n; p++) for (int q = p + 1; q < n; q++)
            {
                double a = h[p, p], d = h[q, q], x = h[p, q];
                if (Math.Abs(x) <= 1e-14 * Math.Sqrt(Math.Abs(a)) * Math.Sqrt(Math.Abs(d))) continue;
                done = false;
                double tau = (d - a) / (2 * x), t = Math.CopySign(1, tau) / (Math.Abs(tau) + Math.Sqrt(1 + tau * tau));
                double c = 1 / Math.Sqrt(1 + t * t), s = t * c;
                h[p, p] = a - t * x; h[q, q] = d + t * x; h[p, q] = h[q, p] = 0;
                for (int i = 0; i < n; i++)
                {
                    (v[i, p], v[i, q]) = (c * v[i, p] - s * v[i, q], s * v[i, p] + c * v[i, q]);
                    if (i == p || i == q) continue;
                    double u = h[i, p], w = h[i, q];
                    h[i, p] = h[p, i] = c * u - s * w; h[i, q] = h[q, i] = s * u + c * w;
                }
            }
            if (done) return v;
        }
        throw new ArithmeticException("Ritz projection failed to diagonalize.");
    }
}
