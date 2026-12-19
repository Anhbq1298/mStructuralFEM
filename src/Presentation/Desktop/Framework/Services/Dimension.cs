namespace Structural.Hosts.Desktop;

/// <summary>Powers of force and length. An angle is stored in radians and shown in degrees.</summary>
internal readonly record struct Dimension(int Force, int Length, bool Angle = false)
{
    public static Dimension None => default;
    public static Dimension Distance => new(0, 1);
    public static Dimension Load => new(1, 0);
    public static Dimension Moment => new(1, 1);
    public static Dimension LineLoad => new(1, -1);
    public static Dimension Pressure => new(1, -2);
    public static Dimension UnitWeight => new(1, -3);
    public static Dimension Rotation => new(0, 0, true);
}
