namespace Structural.Core.Domain;

public static class Conventions
{
    public const double VerticalSineTolerance = 1e-3;
    public const double HorizontalSineTolerance = 1e-5;
    public const double PanelOrientationTolerance = 1e-5;

    public static bool IsVertical(V3 unitDirection)
    {
        return double.Hypot(unitDirection.X, unitDirection.Y) < VerticalSineTolerance;
    }
}
