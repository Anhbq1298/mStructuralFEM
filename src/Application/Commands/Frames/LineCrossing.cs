using Structural.Core.Domain;

namespace Structural.Application.Commands;

internal static class LineCrossing
{
    /// <summary>Parameters along AB and CD where the two lines meet. Null when parallel or skew.</summary>
    public static (double S, double T)? Find(V3 a, V3 b, V3 c, V3 d)
    {
        var u = b - a;
        var v = d - c;
        var normal = u.Cross(v);
        double square = normal.Dot(normal);
        if (square <= 1e-16 * u.Dot(u) * v.Dot(v)) return null;
        double s = (c - a).Cross(v).Dot(normal) / square;
        double t = (c - a).Cross(u).Dot(normal) / square;
        return (a + u * s - (c + v * t)).Length() <= GeometryEdit.Tolerance ? (s, t) : null;
    }
}
