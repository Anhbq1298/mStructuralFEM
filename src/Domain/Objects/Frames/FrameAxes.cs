namespace Structural.Core.Domain;

/// <summary>Local axes of a frame. Axis 2 points up, or along X for a vertical frame, and the angle turns it toward 3.</summary>
public static class FrameAxes
{
    public static V3 Two(V3 one, double angle)
    {
        var up = Conventions.IsVertical(one) ? new V3(1, 0, 0) : new V3(0, 0, 1);
        var two = (up - one * up.Dot(one)).Unit();
        return two * Math.Cos(angle) + one.Cross(two) * Math.Sin(angle);
    }
}
