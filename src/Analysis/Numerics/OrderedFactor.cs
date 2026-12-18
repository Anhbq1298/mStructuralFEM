namespace Structural.Core.Numerics;

public interface ILinearFactor { double[] Solve(double[] rhs); }
// Left-looking LDL in the supplied symmetric equation order.
// A row reaches only ancestors of its lower-triangular entries.
public sealed class OrderedFactor : ILinearFactor
{
    readonly double[] diagonal;
    readonly List<(int row, double value)>[] columns;
    public OrderedFactor(Dictionary<int, double>[] upper, CancellationToken token)
    {
        int n = upper.Length;
        diagonal = new double[n];
        columns = new List<(int, double)>[n];
        var parent = Enumerable.Repeat(-1, n).ToArray();
        var mark = new int[n]; var path = new int[n]; var pattern = new int[n]; var work = new double[n];
        var lower = new List<(int, double)>?[n];
        for (int i = 0; i < n; i++)
            foreach (var (j, v) in upper[i]) if (i != j && v != 0) (lower[j] ??= []).Add((i, v));
        for (int i = 0; i < n; i++)
        {
            token.ThrowIfCancellationRequested();
            double original = upper[i].GetValueOrDefault(i), pivot = original;
            int head = n;
            mark[i] = i + 1;
            if (lower[i] is { } entries) foreach (var (j, v) in entries)
            {
                work[j] = v;
                int depth = 0;
                for (int k = j; mark[k] != i + 1; k = parent[k])
                {
                    mark[k] = i + 1; path[depth++] = k;
                    if (parent[k] < 0) parent[k] = i;
                }
                while (depth > 0) pattern[--head] = path[--depth];
            }
            for (int t = head; t < n; t++)
            {
                int j = pattern[t]; double value = work[j]; work[j] = 0;
                var col = columns[j];
                foreach (var (row, multiplier) in col) work[row] -= multiplier * value;
                double ratio = value / diagonal[j];
                pivot -= ratio * value;
                if (ratio != 0) col.Add((i, ratio));
            }
            if (!double.IsFinite(pivot) || pivot <= 1e-12 * Math.Abs(original)) throw new ArithmeticException($"Unstable equation {i + 1}, pivot {pivot:G6} vs {original:G6}.");
            diagonal[i] = pivot; columns[i] = [];
        }
    }
    public double[] Solve(double[] rhs)
    {
        if (rhs.Length != diagonal.Length) throw new ArgumentException("Wrong RHS size.");
        var x = rhs.ToArray();
        for (int i = 0; i < x.Length; i++)
        {
            double value = x[i]; foreach (var (row, m) in columns[i]) x[row] -= m * value;
            x[i] /= diagonal[i];
        }
        for (int i = x.Length - 1; i >= 0; i--)
        {
            double sum = x[i]; foreach (var (row, m) in columns[i]) sum -= m * x[row]; x[i] = sum;
        }
        if (!x.All(double.IsFinite)) throw new ArithmeticException("Invalid solution.");
        return x;
    }
}
