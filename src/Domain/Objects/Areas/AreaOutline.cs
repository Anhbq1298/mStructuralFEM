using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Shape checks of an area. The outline can have any number of corners and can be concave, but it cannot cross or touch itself.</summary>
public static class AreaOutline
{
    private const double Flat = 1e-9;
    private const double Small = 1e-10;

    /// <summary>Twice the area along each axis. Its direction is the normal for corners that run counter-clockwise.</summary>
    public static V3 Normal(IReadOnlyList<V3> corners)
    {
        var sum = default(V3);
        for (int i = 1; i < corners.Count - 1; i++) sum += (corners[i] - corners[0]).Cross(corners[i + 1] - corners[0]);
        return sum;
    }

    /// <summary>The reason an outline cannot be used, or null.</summary>
    public static string? Problem(IReadOnlyList<V3> corners, bool vertical)
    {
        var sum = Normal(corners);
        if (!(sum.Length() > Small)) return "The outline has no area.";
        var normal = sum.Unit();
        if (vertical ? Math.Abs(normal.Z) > Conventions.PanelOrientationTolerance
            : double.Hypot(normal.X, normal.Y) > Conventions.PanelOrientationTolerance)
        {
            return vertical ? "A wall must be vertical." : "A floor must be horizontal.";
        }
        if (corners.Any(c => Math.Abs((c - corners[0]).Dot(normal)) > Flat)) return "The corners do not lie in one plane.";
        int n = corners.Count;
        for (int i = 0; i < n; i++)
        {
            var (a, b) = (corners[i], corners[(i + 1) % n]);
            if ((b - a).Length() <= Small) return "Two corners coincide.";
            if (Folds(a, b, corners[(i + 2) % n], normal)) return "An edge folds back on the one before it.";
            for (int j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;
                if (Meet(a, b, corners[j], corners[(j + 1) % n], normal)) return "The outline crosses or touches itself.";
            }
        }
        return null;
    }

    /// <summary>True when every corner turns the same way. A corner on a straight edge does not count as convex.</summary>
    public static bool IsConvex(IReadOnlyList<V3> corners)
    {
        var normal = Normal(corners);
        if (!(normal.Length() > Small)) return false;
        var unit = normal.Unit();
        int n = corners.Count;
        return Enumerable.Range(0, n).All(i =>
            (corners[(i + 1) % n] - corners[i]).Cross(corners[(i + 2) % n] - corners[(i + 1) % n]).Dot(unit) > Small);
    }

    /// <summary>True when every corner of the inner outline lies in the plane and inside or on the outer one, and no edges cross.</summary>
    public static bool Contains(IReadOnlyList<V3> outer, IReadOnlyList<V3> inner)
    {
        var normal = Normal(outer).Unit();
        return inner.All(p => Math.Abs((p - outer[0]).Dot(normal)) <= Flat && (Inside(outer, p, normal) || OnEdge(outer, p))) && !Crosses(outer, inner, normal);
    }

    /// <summary>True when two outlines in one plane share some area.</summary>
    public static bool Overlap(IReadOnlyList<V3> a, IReadOnlyList<V3> b)
    {
        var normal = Normal(a).Unit();
        if (b.Any(p => Math.Abs((p - a[0]).Dot(normal)) > Flat)) return false;
        if (Crosses(a, b, normal)) return true;
        bool Strictly(IReadOnlyList<V3> shape, V3 p) => Inside(shape, p, normal) && !OnEdge(shape, p);
        return b.Any(p => Strictly(a, p)) || a.Any(p => Strictly(b, p)) || Strictly(a, b.Aggregate((p, q) => p + q) * (1d / b.Count));
    }

    private static bool OnEdge(IReadOnlyList<V3> shape, V3 p) => Enumerable.Range(0, shape.Count).Any(i => Near(p, shape[i], shape[(i + 1) % shape.Count]));

    private static bool Crosses(IReadOnlyList<V3> a, IReadOnlyList<V3> b, V3 normal)
    {
        double Side(V3 p, V3 q, V3 r) => (q - p).Unit().Cross(r - p).Dot(normal);
        for (int i = 0; i < a.Count; i++)
        {
            for (int j = 0; j < b.Count; j++)
            {
                var (p, q, r, s) = (a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]);
                double r1 = Side(p, q, r), s1 = Side(p, q, s), p1 = Side(r, s, p), q1 = Side(r, s, q);
                if (Math.Min(r1, s1) < -Flat && Math.Max(r1, s1) > Flat && Math.Min(p1, q1) < -Flat && Math.Max(p1, q1) > Flat) return true;
            }
        }
        return false;
    }

    // Sum of the angles under which the edges are seen.
    private static bool Inside(IReadOnlyList<V3> shape, V3 p, V3 normal)
    {
        double turn = 0;
        for (int i = 0; i < shape.Count; i++)
        {
            var (a, b) = (shape[i] - p, shape[(i + 1) % shape.Count] - p);
            turn += Math.Atan2(a.Cross(b).Dot(normal), a.Dot(b));
        }
        return Math.Abs(turn) > Math.PI;
    }

    private static bool Folds(V3 a, V3 b, V3 c, V3 normal)
    {
        var (u, v) = ((b - a).Unit(), (c - b).Length() > Small ? (c - b).Unit() : default);
        return Math.Abs(u.Cross(v).Dot(normal)) <= Small && u.Dot(v) < 0;
    }

    // Distance test first, so that a touch within the tolerance also counts.
    private static bool Meet(V3 a, V3 b, V3 c, V3 d, V3 normal)
    {
        double Side(V3 p, V3 q, V3 r) => (q - p).Unit().Cross(r - p).Dot(normal);
        double c1 = Side(a, b, c), d1 = Side(a, b, d), a1 = Side(c, d, a), b1 = Side(c, d, b);
        if (c1 * d1 < 0 && a1 * b1 < 0) return true;
        return Near(a, c, d) || Near(b, c, d) || Near(c, a, b) || Near(d, a, b);
    }

    private static bool Near(V3 p, V3 a, V3 b)
    {
        var edge = b - a;
        double t = Math.Clamp((p - a).Dot(edge) / edge.Dot(edge), 0, 1);
        return (p - (a + edge * t)).Length() <= Flat;
    }
}
