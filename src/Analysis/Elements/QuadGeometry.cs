using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Four corners on their mean plane. Z holds the distance of each real corner from that plane.</summary>
internal sealed class QuadGeometry
{
    public static readonly double[] Xi = [-1, 1, 1, -1];
    public static readonly double[] Eta = [-1, -1, 1, 1];
    private static readonly double Gauss = 1 / Math.Sqrt(3);

    public readonly double[] X = new double[4];
    public readonly double[] Y = new double[4];
    public readonly double[] Z = new double[4];
    public readonly V3 Ex;
    public readonly V3 Ey;
    public readonly V3 Normal;

    public QuadGeometry(IReadOnlyList<V3> corners)
    {
        if (corners.Count != 4) throw new InvalidDataException("MS1604 A quad needs four corners.");
        var centre = (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25;
        Normal = (corners[2] - corners[0]).Cross(corners[3] - corners[1]).Unit();
        var along = corners[1] + corners[2] - corners[0] - corners[3];
        Ex = (along - Normal * along.Dot(Normal)).Unit();
        Ey = Normal.Cross(Ex);
        for (int i = 0; i < 4; i++)
        {
            var d = corners[i] - centre;
            X[i] = d.Dot(Ex);
            Y[i] = d.Dot(Ey);
            Z[i] = d.Dot(Normal);
        }
        for (int i = 0; i < 4; i++)
        {
            if (!(At(Xi[i], Eta[i]).Det > 0)) throw new InvalidDataException("MS1604 The quad is inverted, folded or not convex.");
        }
    }

    public static IEnumerable<(double Xi, double Eta)> Points() => Xi.Zip(Eta, (a, b) => (a * Gauss, b * Gauss));

    public QuadPoint At(double xi, double eta)
    {
        double xx = 0, xe = 0, yx = 0, ye = 0;
        var n = new double[4];
        for (int i = 0; i < 4; i++)
        {
            n[i] = (1 + xi * Xi[i]) * (1 + eta * Eta[i]) / 4;
            double dx = Xi[i] * (1 + eta * Eta[i]) / 4;
            double de = Eta[i] * (1 + xi * Xi[i]) / 4;
            xx += dx * X[i];
            xe += de * X[i];
            yx += dx * Y[i];
            ye += de * Y[i];
        }
        return new(n, xx, yx, xe, ye);
    }

    /// <summary>Part of a uniform surface quantity that each corner carries, in area units.</summary>
    public double[] Shares()
    {
        var shares = new double[4];
        foreach (var (xi, eta) in Points())
        {
            var p = At(xi, eta);
            for (int i = 0; i < 4; i++) shares[i] += p.N[i] * p.Det;
        }
        return shares;
    }
}
