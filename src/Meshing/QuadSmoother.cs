namespace Structural.Analysis.Meshing;

/// <summary>Moves free nodes only when the worst quad around them gets better.</summary>
internal static class QuadSmoother
{
    public static void Run(List<P2> places, int fixedCount, List<int[]> quads, CancellationToken token)
    {
        var around = new List<int>[places.Count];
        for (int i = 0; i < around.Length; i++) around[i] = [];
        for (int q = 0; q < quads.Count; q++) foreach (int i in quads[q]) around[i].Add(q);
        var neighbours = new int[places.Count][];
        for (int i = fixedCount; i < places.Count; i++)
        {
            neighbours[i] = [.. around[i].SelectMany(q =>
            {
                int at = Array.IndexOf(quads[q], i);
                return new[] { quads[q][(at + 1) % 4], quads[q][(at + 3) % 4] };
            }).Distinct()];
        }
        double Worst(int i) => around[i].Min(q => Score(places[quads[q][0]], places[quads[q][1]], places[quads[q][2]], places[quads[q][3]]));
        void Try(int i, P2 to, ref double best)
        {
            var old = places[i];
            places[i] = to;
            double score = Worst(i);
            if (score > best + 1e-9) best = score;
            else places[i] = old;
        }
        for (int round = 0; round < 30; round++)
        {
            token.ThrowIfCancellationRequested();
            bool moved = false;
            for (int i = fixedCount; i < places.Count; i++)
            {
                if (around[i].Count == 0) continue;
                double start = Worst(i);
                double best = start;
                var mean = new P2(0, 0);
                foreach (int n in neighbours[i]) mean += places[n] * (1d / neighbours[i].Length);
                Try(i, mean, ref best);
                if (best < 1.05)
                {
                    double reach = neighbours[i].Min(n => (places[n] - places[i]).Length()) * 0.3 / (1 + round / 5);
                    for (int k = 0; k < 8; k++)
                    {
                        var (s, c) = Math.SinCos(k * Math.PI / 4);
                        Try(i, places[i] + new P2(c, s) * reach, ref best);
                    }
                }
                moved |= best > start + 1e-4;
            }
            if (!moved) return;
        }
    }

    /// <summary>At least 1 when the corner angles lie between 45 and 135 degrees and the sides differ by no more than three times.</summary>
    private static double Score(P2 a, P2 b, P2 c, P2 d)
    {
        P2 ab = b - a, bc = c - b, cd = d - c, da = a - d;
        double l1 = ab.Length(), l2 = bc.Length(), l3 = cd.Length(), l4 = da.Length();
        double sine = Math.Min(Math.Min(da.Cross(ab) / (l4 * l1), ab.Cross(bc) / (l1 * l2)), Math.Min(bc.Cross(cd) / (l2 * l3), cd.Cross(da) / (l3 * l4)));
        double ratio = Math.Min(Math.Min(l1, l2), Math.Min(l3, l4)) / Math.Max(Math.Max(l1, l2), Math.Max(l3, l4));
        return Math.Min(sine / Math.Sqrt(0.5), 3 * ratio);
    }
}
