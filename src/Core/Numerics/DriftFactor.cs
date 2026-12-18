namespace Structural.Core.Numerics;
// Apply (K-B'B)^-1 through a small system on story translations.
public sealed class DriftFactor : ILinearFactor
{
    readonly ILinearFactor elastic, small;
    readonly double[][] responses;
    readonly (int index, double value)[][] rows;
    public DriftFactor(ILinearFactor factor, int size, (int index, double value)[][] drift, CancellationToken token)
    {
        elastic = factor; rows = drift; responses = new double[rows.Length][];
        var reduced = new Sparse(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            token.ThrowIfCancellationRequested(); var b = new double[size];
            foreach (var (r, x) in rows[i]) b[r] += x;
            var response = responses[i] = elastic.Solve(b);
            for (int j = 0; j <= i; j++) reduced.Add(j, i, (i == j ? 1 : 0) - Product(j, response));
        }
        small = reduced.Factorize(token);
    }
    double Product(int i, double[] u)
    {
        double v = 0; foreach (var (j, x) in rows[i]) v += x * u[j]; return v;
    }
    public double[] Solve(double[] rhs)
    {
        var x = elastic.Solve(rhs);
        var y = small.Solve(Enumerable.Range(0, rows.Length).Select(i => Product(i, x)).ToArray());
        for (int i = 0; i < rows.Length; i++) for (int j = 0; j < x.Length; j++) x[j] += responses[i][j] * y[i];
        return x;
    }
}
