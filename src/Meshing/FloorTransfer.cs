using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Splits a uniform load on a membrane floor among its edges. Total force and moment stay the same.</summary>
internal static class FloorTransfer
{
    private const double Small = 1e-9;
    private const double SnapDegrees = 0.6;

    /// <param name="distribution">Null shares equally between the pairs of opposite edges that have supports.</param>
    /// <param name="along">Span direction of a one-way floor.</param>
    /// <param name="supported">Tells whether beams or walls support a whole edge.</param>
    public static EdgeLoad[] Split(IReadOnlyList<V3> outline, GravityDistribution? distribution, V3 along, string name, Func<V3, V3, bool> supported)
    {
        var corners = Simplify(outline);
        if (!AreaOutline.IsConvex(corners)) throw Error(name, "has a concave outline. Divide it or use a shell section.");
        if (distribution == GravityDistribution.OneWay) return OneWay(corners, along);
        if (!IsRectangle(corners)) throw Error(name, "is not a rectangle. Choose one-way distribution or use a shell section.");
        return distribution == GravityDistribution.TwoWay ? TwoWay(corners) : Pairs(corners, name, supported);
    }

    private static EdgeLoad[] Pairs(V3[] c, string name, Func<V3, V3, bool> supported)
    {
        bool[] held = [.. Enumerable.Range(0, 4).Select(i => supported(c[i], c[(i + 1) % 4]))];
        if (held.Count(h => h) == 3) throw Error(name, "has supports on three edges. Choose one-way or two-way distribution.");
        int[] pairs = [.. Enumerable.Range(0, 2).Where(i => held[i] && held[i + 2])];
        if (pairs.Length == 0) throw Error(name, "needs beams or walls along two opposite edges.");
        var loads = new List<EdgeLoad>();
        foreach (int pair in pairs)
        {
            double width = (c[(pair + 2) % 4] - c[pair + 1]).Length() / (2 * pairs.Length);
            foreach (int i in new[] { pair, pair + 2 })
            {
                var (a, b) = (c[i], c[(i + 1) % 4]);
                loads.Add(new(a, b, 0, (b - a).Length(), width, width));
            }
        }
        return [.. loads];
    }

    // Each point goes to its nearest edge: trapezoids on the long edges, triangles on the short ones.
    private static EdgeLoad[] TwoWay(V3[] c)
    {
        double depth = Math.Min((c[1] - c[0]).Length(), (c[2] - c[1]).Length()) / 2;
        var loads = new List<EdgeLoad>();
        for (int i = 0; i < 4; i++)
        {
            var (a, b) = (c[i], c[(i + 1) % 4]);
            double length = (b - a).Length();
            loads.Add(new(a, b, 0, depth, 0, depth));
            if (length - 2 * depth > Small) loads.Add(new(a, b, depth, length - depth, depth, depth));
            loads.Add(new(a, b, length - depth, length, depth, 0));
        }
        return [.. loads];
    }

    // Strips along the span leave half of their load at each end.
    private static EdgeLoad[] OneWay(V3[] c, V3 along)
    {
        along = Snap(c, along);
        var across = AreaOutline.Normal(c).Unit().Cross(along);
        double[] cuts = [.. c.Select(p => p.Dot(across)).Order()];
        double Strip(double t)
        {
            double low = double.PositiveInfinity, high = double.NegativeInfinity;
            for (int i = 0; i < c.Length; i++)
            {
                var (a, b) = (c[i], c[(i + 1) % c.Length]);
                double ta = a.Dot(across) - t, tb = b.Dot(across) - t;
                if (ta < 0 == tb < 0) continue;
                double x = (a + (b - a) * (ta / (ta - tb))).Dot(along);
                low = Math.Min(low, x);
                high = Math.Max(high, x);
            }
            return high - low;
        }
        var loads = new List<EdgeLoad>();
        for (int i = 0; i < c.Length; i++)
        {
            var (a, b) = (c[i], c[(i + 1) % c.Length]);
            double length = (b - a).Length(), start = a.Dot(across), rate = (b.Dot(across) - start) / length;
            if (Math.Abs(rate) < Small) continue;
            double[] stops = [.. cuts.Select(t => (t - start) / rate).Where(s => s > Small && s < length - Small).Append(0).Append(length).Order()];
            for (int n = 1; n < stops.Length; n++)
            {
                double size = stops[n] - stops[n - 1];
                if (size <= Small) continue;
                // The strip length is linear here. Two inner points avoid the jumps at corners.
                double p = Strip(start + rate * (stops[n - 1] + size / 4)), q = Strip(start + rate * (stops[n - 1] + size * 3 / 4));
                double share = Math.Abs(rate) / 2;
                loads.Add(new(a, b, stops[n - 1], stops[n], (1.5 * p - 0.5 * q) * share, (1.5 * q - 0.5 * p) * share));
            }
        }
        return [.. loads];
    }

    // A span direction is often typed in whole degrees. It follows an edge that it nearly runs along.
    private static V3 Snap(V3[] c, V3 along)
    {
        var edge = c.Select((p, i) => (c[(i + 1) % c.Length] - p).Unit()).MaxBy(e => Math.Abs(e.Dot(along)));
        return edge.Cross(along).Length() > Math.Sin(SnapDegrees * Math.PI / 180) ? along : edge.Dot(along) < 0 ? edge * -1 : edge;
    }

    private static V3[] Simplify(IReadOnlyList<V3> outline) => [.. outline.Where((p, i) =>
        (p - outline[(i + outline.Count - 1) % outline.Count]).Unit().Cross((outline[(i + 1) % outline.Count] - p).Unit()).Length() > 1e-9)];

    private static bool IsRectangle(V3[] c) => c.Length == 4 &&
        Enumerable.Range(0, 4).All(i => Math.Abs((c[(i + 1) % 4] - c[i]).Unit().Dot((c[(i + 2) % 4] - c[(i + 1) % 4]).Unit())) <= 1e-9);

    private static InvalidDataException Error(string name, string problem) => new($"MS1205 Membrane floor {name} {problem}");
}
