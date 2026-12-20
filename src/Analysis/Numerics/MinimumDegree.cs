namespace Structural.Core.Numerics;

/// <summary>
/// Elimination order that keeps the factor small: the next unknown is the one with the fewest remaining neighbours.
/// Eliminated unknowns stay as cliques, unknowns with equal neighbours are treated as one, and degrees are upper bounds
/// (method of Amestoy, Davis and Duff, 1996). Ties go to a fixed choice, so the order is repeatable.
/// </summary>
internal sealed class MinimumDegree
{
    private readonly int n;
    // Remaining direct neighbours, cliques that hold an unknown, and the members of each clique.
    private readonly List<int>[] near;
    private readonly List<int>[] cliques;
    private readonly List<int>?[] members;
    // Unknowns that one entry stands for. Zero when it was joined to another one or eliminated.
    private readonly int[] weight;
    private readonly List<int>?[] joined;
    private readonly int[] degree;
    private readonly int[] head;
    private readonly int[] next;
    private readonly int[] last;

    private MinimumDegree(int[] start, int[] adjacent)
    {
        n = start.Length - 1;
        near = new List<int>[n];
        cliques = new List<int>[n];
        members = new List<int>?[n];
        joined = new List<int>?[n];
        weight = new int[n];
        degree = new int[n];
        head = new int[n + 1];
        next = new int[n];
        last = new int[n];
        Array.Fill(head, -1);
        Array.Fill(weight, 1);
        for (int i = n - 1; i >= 0; i--)
        {
            near[i] = [.. adjacent.AsSpan(start[i], start[i + 1] - start[i])];
            cliques[i] = [];
            degree[i] = near[i].Count;
            Enter(i);
        }
    }

    /// <summary>Old index at each new place. Neighbours of i are adjacent[start[i]..start[i + 1]], without i.</summary>
    public static int[] Order(int[] start, int[] adjacent, CancellationToken token) => new MinimumDegree(start, adjacent).Run(token);

    private void Enter(int i)
    {
        int d = degree[i];
        next[i] = head[d];
        last[i] = -1;
        if (head[d] >= 0) last[head[d]] = i;
        head[d] = i;
    }

    private void Leave(int i)
    {
        if (last[i] >= 0) next[last[i]] = next[i];
        else head[degree[i]] = next[i];
        if (next[i] >= 0) last[next[i]] = last[i];
    }

    private int[] Run(CancellationToken token)
    {
        var order = new List<int>(n);
        var mark = new int[n];
        var outside = new int[n];
        var seen = new int[n];
        int stamp = 0, lowest = 0;
        var buckets = new Dictionary<long, List<int>>();
        while (order.Count < n)
        {
            token.ThrowIfCancellationRequested();
            while (head[lowest] < 0) lowest++;
            int p = head[lowest];
            Leave(p);
            stamp++;
            mark[p] = stamp;
            // Everything that still touches p becomes one clique.
            var clique = new List<int>();
            int size = 0;
            void Take(int i)
            {
                if (weight[i] == 0 || mark[i] == stamp) return;
                mark[i] = stamp;
                clique.Add(i);
                size += weight[i];
            }
            foreach (int i in near[p]) Take(i);
            foreach (int e in cliques[p])
            {
                if (members[e] is not { } old) continue;
                foreach (int i in old) Take(i);
                members[e] = null;
            }
            int own = weight[p];
            weight[p] = 0;
            Append(order, p);
            near[p] = cliques[p] = [];
            int left = n - order.Count;
            // Part of every other clique that lies outside the new one.
            foreach (int i in clique)
            foreach (int e in cliques[i])
            {
                if (members[e] is not { } old) continue;
                if (seen[e] != stamp)
                {
                    seen[e] = stamp;
                    outside[e] = old.Sum(k => weight[k]);
                }
                outside[e] -= weight[i];
            }
            buckets.Clear();
            foreach (int i in clique)
            {
                Leave(i);
                long hash = p;
                int bound = size - weight[i];
                var keep = new List<int>(cliques[i].Count + 1);
                foreach (int e in cliques[i])
                {
                    if (members[e] == null) continue;
                    if (outside[e] == 0)
                    {
                        members[e] = null;
                        continue;
                    }
                    keep.Add(e);
                    bound += outside[e];
                    hash += e;
                }
                keep.Add(p);
                cliques[i] = keep;
                int count = 0;
                var direct = near[i];
                for (int a = 0; a < direct.Count; a++)
                {
                    int j = direct[a];
                    if (weight[j] == 0 || mark[j] == stamp) continue;
                    direct[count++] = j;
                    bound += weight[j];
                    hash += j;
                }
                direct.RemoveRange(count, direct.Count - count);
                degree[i] = Math.Min(Math.Min(left - weight[i], bound), degree[i] + size - weight[i]);
                hash = hash * 31 + keep.Count * 7919L + count;
                if (!buckets.TryGetValue(hash, out var same)) buckets[hash] = same = [];
                same.Add(i);
            }
            foreach (var same in buckets.Values.Where(s => s.Count > 1)) Join(same);
            clique.RemoveAll(i => weight[i] == 0);
            foreach (int i in clique)
            {
                degree[i] = Math.Max(0, Math.Min(degree[i], n - 1));
                Enter(i);
                lowest = Math.Min(lowest, degree[i]);
            }
            if (clique.Count > 0) members[p] = clique;
            if (own == 0) throw new InvalidOperationException("An eliminated unknown was chosen again.");
        }
        return [.. order];
    }

    private void Join(List<int> same)
    {
        for (int a = 0; a < same.Count; a++)
        {
            int i = same[a];
            if (weight[i] == 0) continue;
            HashSet<int>? direct = null, shared = null;
            for (int b = a + 1; b < same.Count; b++)
            {
                int j = same[b];
                if (weight[j] == 0 || near[j].Count != near[i].Count || cliques[j].Count != cliques[i].Count) continue;
                direct ??= [.. near[i]];
                shared ??= [.. cliques[i]];
                if (!near[j].TrueForAll(direct.Contains) || !cliques[j].TrueForAll(shared.Contains)) continue;
                degree[i] -= weight[j];
                weight[i] += weight[j];
                weight[j] = 0;
                (joined[i] ??= []).Add(j);
                near[j] = cliques[j] = [];
            }
        }
    }

    private void Append(List<int> order, int i)
    {
        var open = new Stack<int>([i]);
        while (open.TryPop(out int k))
        {
            order.Add(k);
            if (joined[k] is { } others) foreach (int j in others) open.Push(j);
        }
    }
}
