namespace Structural.Core.Domain;

/// <summary>A fixed number of places where the forces of a frame are reported, ends included. A frame without it uses the automatic number.</summary>
public sealed record OutputStations(int Count = 2)
{
    public const int Minimum = 2;
    public const int Maximum = 10001;

    public static bool Allows(double count) => count % 1 == 0 && count is >= Minimum and <= Maximum;
}
