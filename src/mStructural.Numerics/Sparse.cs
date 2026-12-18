namespace Structural;
// Upper triangle, one dictionary per active elimination front.
public sealed class Sparse(int size)
{
    readonly Dictionary<int, double>[] rows = Enumerable.Range(0, size).Select(_ => new Dictionary<int, double>()).ToArray();
    public void Add(int i, int j, double value)
    {
        if (value == 0) return;
        if (i > j) (i, j) = (j, i);
        rows[i][j] = rows[i].GetValueOrDefault(j) + value;
    }
    public Factor Factorize(CancellationToken token = default)
    {
        var a = new Sparse(rows.Length);
        for (int i = 0; i < rows.Length; i++) a.rows[i] = new(rows[i]);
        var d = new double[rows.Length];
        for (int k = 0; k < rows.Length; k++)
        {
            token.ThrowIfCancellationRequested();
            var r = a.rows[k];
            d[k] = r.GetValueOrDefault(k);
            if (!double.IsFinite(d[k]) || d[k] <= 1e-12 * Math.Abs(rows[k].GetValueOrDefault(k))) throw new ArithmeticException($"Unstable or ill-conditioned system at equation {k + 1}.");
            r.Remove(k);
            foreach (var (i, x) in r)
                foreach (var (j, y) in r)
                    if (j >= i) a.Add(i, j, -(x / d[k]) * y);
            foreach (int j in r.Keys) r[j] /= d[k];
        }
        return new Factor(a.rows, d);
    }
    public sealed class Factor(Dictionary<int, double>[] upper, double[] d)
    {
        public double[] Solve(double[] rhs)
        {
            if (rhs.Length != d.Length) throw new ArgumentException();
            var x = rhs.ToArray();
            for (int i = 0; i < x.Length; i++)
            {
                foreach (var (j, v) in upper[i]) x[j] -= v * x[i];
                x[i] /= d[i];
            }
            for (int i = x.Length - 1; i >= 0; i--)
                foreach (var (j, v) in upper[i]) x[i] -= v * x[j];
            if (!x.All(double.IsFinite)) throw new ArithmeticException("Nonfinite solution");
            return x;
        }
    }
}
