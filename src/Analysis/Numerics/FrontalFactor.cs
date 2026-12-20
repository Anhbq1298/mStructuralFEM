using System.Numerics;

namespace Structural.Core.Numerics;

/// <summary>
/// Multifrontal LDL of a symmetric positive definite matrix in a minimum degree order. Columns with the same pattern are
/// eliminated together in dense fronts. Fronts run in parallel, but each adds its children in a fixed order, so the result does
/// not depend on the number of threads. It does not change pivots. A small or negative one stops the factorization.
/// </summary>
public sealed class FrontalFactor : ILinearFactor
{
    private const int Panel = 48;
    private const double Smallest = 1e-12;
    // Any index made from this is negative or overflows, so it cannot pass unnoticed.
    private const int Absent = int.MinValue;

    private sealed class Front
    {
        public int First;
        public int Columns;
        // Equations of the front in new numbering. The first ones are its own columns.
        public int[] Rows = [];
        public List<int> Children = [];
        public int Parent = -1;
        public int Waiting;
        // Columns of L, each with Rows.Length entries, and then the part passed on.
        public double[] Values = [];
        public double[]? Update;
    }

    private readonly int size;
    private readonly int[] order;
    private readonly double[] diagonal;
    private readonly Front[] fronts;

    internal FrontalFactor(Dictionary<int, double>[] upper, int threads, CancellationToken token)
    {
        size = upper.Length;
        var start = new int[size + 1];
        for (int i = 0; i < size; i++) foreach (var (j, v) in upper[i]) if (j != i && v != 0)
        {
            start[i + 1]++;
            start[j + 1]++;
        }
        for (int i = 0; i < size; i++) start[i + 1] += start[i];
        var near = new int[start[size]];
        var at = start[..size];
        for (int i = 0; i < size; i++) foreach (var (j, v) in upper[i]) if (j != i && v != 0)
        {
            near[at[i]++] = j;
            near[at[j]++] = i;
        }
        order = MinimumDegree.Order(start, near, token);
        var place = Inverse(order);
        var parent = Tree(start, near, order, place);
        // Children right before their parents, so that equal columns become neighbours.
        order = [.. PostOrder(parent).Select(i => order[i])];
        place = Inverse(order);
        parent = Tree(start, near, order, place);
        fronts = Fronts(start, near, place, parent, token);
        diagonal = new double[size];
        Factor(upper, place, Math.Max(1, threads), token);
    }

    public long Entries => fronts.Sum(f => (long)f.Values.Length);

    private static int[] Inverse(int[] order)
    {
        var place = new int[order.Length];
        for (int i = 0; i < order.Length; i++) place[order[i]] = i;
        return place;
    }

    private static int[] Tree(int[] start, int[] near, int[] order, int[] place)
    {
        int n = order.Length;
        var parent = new int[n];
        var top = new int[n];
        for (int i = 0; i < n; i++)
        {
            parent[i] = top[i] = -1;
            for (int p = start[order[i]]; p < start[order[i] + 1]; p++)
            {
                for (int k = place[near[p]]; k >= 0 && k < i;)
                {
                    int next = top[k];
                    top[k] = i;
                    if (next < 0)
                    {
                        parent[k] = i;
                        break;
                    }
                    k = next == i ? n : next;
                }
            }
        }
        return parent;
    }

    private static int[] PostOrder(int[] parent)
    {
        int n = parent.Length;
        var head = new int[n];
        var next = new int[n];
        Array.Fill(head, -1);
        var stack = new Stack<int>();
        for (int i = n - 1; i >= 0; i--)
        {
            if (parent[i] < 0) continue;
            next[i] = head[parent[i]];
            head[parent[i]] = i;
        }
        for (int i = n - 1; i >= 0; i--) if (parent[i] < 0) stack.Push(i);
        var post = new int[n];
        int count = 0;
        while (stack.TryPeek(out int v))
        {
            int child = head[v];
            if (child < 0)
            {
                post[count++] = stack.Pop();
                continue;
            }
            head[v] = next[child];
            stack.Push(child);
        }
        return post;
    }

    private Front[] Fronts(int[] start, int[] near, int[] place, int[] parent, CancellationToken token)
    {
        // Entries below the diagonal of each column, by walking up the tree from every entry of a row.
        var count = new int[size];
        var mark = new int[size];
        Array.Fill(mark, -1);
        for (int i = 0; i < size; i++)
        {
            mark[i] = i;
            for (int p = start[order[i]]; p < start[order[i] + 1]; p++)
            {
                for (int k = place[near[p]]; k < i && mark[k] != i; k = parent[k])
                {
                    mark[k] = i;
                    count[k]++;
                }
            }
        }
        var first = new List<int>();
        for (int j = 0; j < size; j++)
        {
            if (j == 0 || parent[j - 1] != j || count[j] != count[j - 1] - 1) first.Add(j);
        }
        // A front joins the next one when that wastes few zeros. Larger fronts are faster.
        var merged = new List<(int First, int Columns, int Below, long Zeros)>();
        for (int s = 0; s < first.Count; s++)
        {
            int end = s + 1 < first.Count ? first[s + 1] : size;
            var own = (First: first[s], Columns: end - first[s], Below: count[end - 1], Zeros: 0L);
            while (merged.Count > 0)
            {
                var last = merged[^1];
                int tail = last.First + last.Columns - 1;
                if (parent[tail] != own.First) break;
                int columns = last.Columns + own.Columns;
                long zeros = last.Zeros + own.Zeros + (long)last.Columns * (own.Columns + own.Below - last.Below);
                double share = zeros / ((double)columns * (columns + own.Below));
                if (share > (columns <= 8 ? 0.4 : columns <= 32 ? 0.15 : 0.05)) break;
                own = (last.First, columns, own.Below, zeros);
                merged.RemoveAt(merged.Count - 1);
            }
            merged.Add(own);
        }
        var result = new Front[merged.Count];
        var owner = new int[size];
        for (int s = 0; s < result.Length; s++)
        {
            result[s] = new() { First = merged[s].First, Columns = merged[s].Columns };
            Array.Fill(owner, s, merged[s].First, merged[s].Columns);
        }
        Array.Fill(mark, -1);
        for (int s = 0; s < result.Length; s++)
        {
            token.ThrowIfCancellationRequested();
            var front = result[s];
            int end = front.First + front.Columns;
            var below = new List<int>();
            void Take(int row)
            {
                if (row < end || mark[row] == s) return;
                mark[row] = s;
                below.Add(row);
            }
            for (int j = front.First; j < end; j++)
            {
                for (int p = start[order[j]]; p < start[order[j] + 1]; p++) Take(place[near[p]]);
            }
            foreach (int c in front.Children)
            {
                var child = result[c];
                for (int r = child.Columns; r < child.Rows.Length; r++) Take(child.Rows[r]);
            }
            below.Sort();
            front.Rows = [.. Enumerable.Range(front.First, front.Columns), .. below];
            if (below.Count == 0) continue;
            front.Parent = owner[below[0]];
            result[front.Parent].Children.Add(s);
            result[front.Parent].Waiting++;
        }
        return result;
    }

    private void Factor(Dictionary<int, double>[] upper, int[] place, int threads, CancellationToken token)
    {
        // Entries of the matrix by new column.
        var columns = new List<(int Row, double Value)>[size];
        for (int i = 0; i < size; i++) columns[i] = [];
        for (int i = 0; i < size; i++) foreach (var (j, v) in upper[i])
        {
            // Terms that cancelled are not part of the layout.
            if (v == 0) continue;
            int a = place[i], b = place[j];
            columns[Math.Min(a, b)].Add((Math.Max(a, b), v));
        }
        var ready = new System.Collections.Concurrent.BlockingCollection<int>(new System.Collections.Concurrent.ConcurrentStack<int>());
        for (int s = fronts.Length - 1; s >= 0; s--) if (fronts[s].Waiting == 0) ready.Add(s);
        int left = fronts.Length;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        Exception? error = null;
        void Work()
        {
            try
            {
                var local = new int[size];
                Array.Fill(local, Absent);
                foreach (int s in ready.GetConsumingEnumerable(stop.Token))
                {
                    Eliminate(fronts[s], columns, local, threads, stop.Token);
                    int up = fronts[s].Parent;
                    if (up >= 0 && Interlocked.Decrement(ref fronts[up].Waiting) == 0) ready.Add(up);
                    if (Interlocked.Decrement(ref left) == 0) ready.CompleteAdding();
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            catch (Exception e)
            {
                Interlocked.CompareExchange(ref error, e, null);
                stop.Cancel();
            }
        }
        if (size == 0) return;
        Task.WaitAll([.. Enumerable.Range(0, threads).Select(_ => Task.Factory.StartNew(Work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))]);
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        token.ThrowIfCancellationRequested();
    }

    private void Eliminate(Front front, List<(int Row, double Value)>[] columns, int[] local, int threads, CancellationToken token)
    {
        int m = front.Rows.Length;
        int k = front.Columns;
        var a = GC.AllocateUninitializedArray<double>(checked(m * m));
        Array.Clear(a);
        for (int r = 0; r < m; r++) local[front.Rows[r]] = r;
        for (int j = 0; j < k; j++)
        {
            foreach (var (row, value) in columns[front.First + j]) a[j * m + local[row]] += value;
        }
        var original = new double[k];
        for (int j = 0; j < k; j++) original[j] = a[j * m + j];
        foreach (int c in front.Children)
        {
            var child = fronts[c];
            int n = child.Rows.Length - child.Columns;
            var update = child.Update!;
            for (int j = 0; j < n; j++)
            {
                int column = checked(local[child.Rows[child.Columns + j]] * m);
                for (int i = j; i < n; i++) a[column + local[child.Rows[child.Columns + i]]] += update[j * n + i];
            }
            child.Update = null;
        }
        // A row that is missing from a later front then fails at once.
        foreach (int row in front.Rows) local[row] = Absent;
        for (int begin = 0; begin < k; begin += Panel)
        {
            token.ThrowIfCancellationRequested();
            int end = Math.Min(k, begin + Panel);
            for (int j = begin; j < end; j++)
            {
                Subtract(a, m, j, begin, j);
                double pivot = a[j * m + j];
                if (!double.IsFinite(pivot) || pivot <= Smallest * Math.Abs(original[j]))
                {
                    throw new ArithmeticException($"Unstable equation {order[front.First + j] + 1}, pivot {pivot:G6} vs {original[j]:G6}.");
                }
                diagonal[front.First + j] = pivot;
                var column = a.AsSpan(j * m + j + 1, m - j - 1);
                double scale = 1 / pivot;
                for (int i = 0; i < column.Length; i++) column[i] *= scale;
            }
            if ((long)(m - end) * (m - end) * (end - begin) > 2_000_000 && threads > 1)
            {
                Parallel.For(end, m, new ParallelOptions { MaxDegreeOfParallelism = threads }, c => Subtract(a, m, c, begin, end));
            }
            else
            {
                for (int c = end; c < m; c++) Subtract(a, m, c, begin, end);
            }
        }
        front.Values = k == m ? a : a.AsSpan(0, m * k).ToArray();
        if (k == m) return;
        int rest = m - k;
        var passed = GC.AllocateUninitializedArray<double>(rest * rest);
        for (int j = 0; j < rest; j++) a.AsSpan((k + j) * m + k + j, rest - j).CopyTo(passed.AsSpan(j * rest + j));
        front.Update = passed;

        // Column c less the effect of the eliminated columns from, to.
        void Subtract(double[] values, int rows, int c, int from, int to)
        {
            int length = rows - c;
            var t = values.AsSpan(c * rows + c, length);
            int p = from;
            int width = Vector<double>.Count;
            for (; p + 4 <= to; p += 4)
            {
var x0 = values.AsSpan(p * rows + c, length);
                var x1 = values.AsSpan((p + 1) * rows + c, length);
                var x2 = values.AsSpan((p + 2) * rows + c, length);
                var x3 = values.AsSpan((p + 3) * rows + c, length);
                int f = front.First + p;
                double s0 = x0[0] * diagonal[f], s1 = x1[0] * diagonal[f + 1], s2 = x2[0] * diagonal[f + 2], s3 = x3[0] * diagonal[f + 3];
                var (v0, v1, v2, v3) = (new Vector<double>(s0), new Vector<double>(s1), new Vector<double>(s2), new Vector<double>(s3));
                int i = 0;
                for (; i + width <= length; i += width)
                {
                    var sum = new Vector<double>(t[i..]) - v0 * new Vector<double>(x0[i..]) - v1 * new Vector<double>(x1[i..]) - v2 * new Vector<double>(x2[i..]) - v3 * new Vector<double>(x3[i..]);
                    sum.CopyTo(t[i..]);
                }
                for (; i < length; i++) t[i] = t[i] - s0 * x0[i] - s1 * x1[i] - s2 * x2[i] - s3 * x3[i];
            }
            for (; p < to; p++)
            {
                var x = values.AsSpan(p * rows + c, length);
                double s = x[0] * diagonal[front.First + p];
                for (int i = 0; i < length; i++) t[i] -= s * x[i];
            }
        }
    }

    public double[] Solve(double[] rhs)
    {
        if (rhs.Length != size) throw new ArgumentException("Wrong RHS size.");
        var x = new double[size];
        for (int i = 0; i < size; i++) x[i] = rhs[order[i]];
        foreach (var front in fronts)
        {
            int m = front.Rows.Length;
            for (int j = 0; j < front.Columns; j++)
            {
                double value = x[front.First + j];
                if (value == 0) continue;
                int column = j * m;
                for (int i = j + 1; i < m; i++) x[front.Rows[i]] -= front.Values[column + i] * value;
            }
        }
        for (int i = 0; i < size; i++) x[i] /= diagonal[i];
        for (int s = fronts.Length - 1; s >= 0; s--)
        {
            var front = fronts[s];
            int m = front.Rows.Length;
            for (int j = front.Columns - 1; j >= 0; j--)
            {
                double sum = x[front.First + j];
                int column = j * m;
                for (int i = j + 1; i < m; i++) sum -= front.Values[column + i] * x[front.Rows[i]];
                x[front.First + j] = sum;
            }
        }
        var result = new double[size];
        for (int i = 0; i < size; i++) result[order[i]] = x[i];
        if (!result.All(double.IsFinite)) throw new ArithmeticException("Invalid solution.");
        return result;
    }
}
