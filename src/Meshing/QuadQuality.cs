using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Shape of one quad: corner angles in degrees, longest over shortest side, and the worst corner Jacobian (1 for a rectangle).</summary>
internal readonly record struct QuadQuality(double MinimumAngle, double MaximumAngle, double Aspect, double Jacobian)
{
    public bool IsGood => MinimumAngle >= 45 - 1e-6 && MaximumAngle <= 135 + 1e-6 && Aspect <= 3 + 1e-9 && Jacobian >= 0.5;

    public static QuadQuality Of(P2 a, P2 b, P2 c, P2 d) => Of(new V3(a.X, a.Y, 0), new(b.X, b.Y, 0), new(c.X, c.Y, 0), new(d.X, d.Y, 0));

    public static QuadQuality Of(V3 a, V3 b, V3 c, V3 d)
    {
        V3[] p = [a, b, c, d];
        var normal = (c - a).Cross(d - b);
        var sides = p.Select((x, i) => p[(i + 1) % 4] - x).ToArray();
        double low = double.PositiveInfinity, high = 0, worst = double.PositiveInfinity;
        if (!(normal.Length() > 1e-10) || sides.Any(s => !(s.Length() > 1e-10))) return new(0, 360, double.PositiveInfinity, 0);
        for (int i = 0; i < 4; i++)
        {
            var next = sides[i].Unit();
            var last = (sides[(i + 3) % 4] * -1).Unit();
            double sine = next.Cross(last).Dot(normal.Unit());
            double angle = Math.Atan2(sine, next.Dot(last)) * 180 / Math.PI;
            if (angle < 0) angle += 360;
            low = Math.Min(low, angle);
            high = Math.Max(high, angle);
            worst = Math.Min(worst, sine);
        }
        // Corners that turn the wrong way cannot show up in the angle to the mean normal alone.
        return new(low, high, sides.Max(s => s.Length()) / sides.Min(s => s.Length()), worst);
    }
}
