namespace Structural.Core.Domain;

/// <summary>Global polar coordinates in metres and degrees. The polar angle starts at +Z.</summary>
public readonly record struct PointCoordinates(double RadiusXY, double RadiusXYZ,
    double? AzimuthDegrees, double? PolarDegrees)
{
    public static PointCoordinates From(V3 position)
    {
        double xy = double.Hypot(position.X, position.Y);
        double xyz = double.Hypot(xy, position.Z);
        if (!double.IsFinite(xyz))
        {
            throw new InvalidDataException("MS1202 Point radius must be finite.");
        }
        const double degrees = 180 / Math.PI;
        return new(xy, xyz, xy == 0 ? null : Math.Atan2(position.Y, position.X) * degrees,
            xyz == 0 ? null : Math.Atan2(xy, position.Z) * degrees);
    }
}
