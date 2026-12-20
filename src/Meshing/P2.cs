namespace Structural.Analysis.Meshing;

/// <summary>A point in the plane of one area.</summary>
internal readonly record struct P2(double X, double Y)
{
    public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Y + b.Y);
    public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Y - b.Y);
    public static P2 operator *(P2 a, double t) => new(a.X * t, a.Y * t);
    public double Cross(P2 b) => X * b.Y - Y * b.X;
    public double Dot(P2 b) => X * b.X + Y * b.Y;
    public double Length() => double.Hypot(X, Y);
    public double Angle() => Math.Atan2(Y, X);

    public double DistanceToSegment(P2 a, P2 b)
    {
        var along = b - a;
        double t = Math.Clamp((this - a).Dot(along) / along.Dot(along), 0, 1);
        return (this - a - along * t).Length();
    }
}
