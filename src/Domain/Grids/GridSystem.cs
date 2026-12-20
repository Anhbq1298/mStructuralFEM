using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Cartesian grid. Origin in global metres, rotation counter-clockwise in degrees.</summary>
public sealed record GridSystem(string Name, double X, double Y, double RotationDegrees, ImmutableArray<GridLine> Lines)
{
    public V3 ToGlobal(double x, double y, double z = 0)
    {
        var (sin, cos) = Math.SinCos(RotationDegrees * Math.PI / 180);
        return new(X + x * cos - y * sin, Y + x * sin + y * cos, z);
    }
}
