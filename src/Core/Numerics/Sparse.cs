namespace Structural.Core.Numerics;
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
    public double Diagonal(int i) => rows[i].GetValueOrDefault(i);
    public OrderedFactor Factorize(CancellationToken token = default) => new(rows, token);
}
