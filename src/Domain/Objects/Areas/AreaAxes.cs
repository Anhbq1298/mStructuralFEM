namespace Structural.Core.Domain;

/// <summary>Local axes of an area. 3 is the normal, 2 points up or along Y on a floor, and the angle turns 1 toward 2.</summary>
public static class AreaAxes
{
    public static V3[] Of(IReadOnlyList<V3> corners, double degrees = 0)
    {
        var normal = AreaOutline.Normal(corners).Unit();
        var up = double.Hypot(normal.X, normal.Y) <= Conventions.PanelOrientationTolerance ? new V3(0, 1, 0) : new V3(0, 0, 1);
        var one = up.Cross(normal).Unit();
        var two = normal.Cross(one);
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return [one * cos + two * sin, two * cos - one * sin, normal];
    }
}
