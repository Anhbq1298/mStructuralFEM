namespace Structural.Application.Interop.E2k;

/// <summary>File units expressed in newtons and metres.</summary>
public sealed record E2kUnits(string Force, string Length, double NewtonsPerForce, double MetresPerLength)
{
    public static E2kUnits NewtonMetre { get; } = new("N", "M", 1, 1);
    public static E2kUnits KilonewtonMetre { get; } = new("KN", "M", 1000, 1);
    public static E2kUnits NewtonMillimetre { get; } = new("N", "MM", 1, 0.001);
    public static E2kUnits KilonewtonMillimetre { get; } = new("KN", "MM", 1000, 0.001);

    public static E2kUnits Find(string force, string length) =>
        new[] { NewtonMetre, KilonewtonMetre, NewtonMillimetre, KilonewtonMillimetre }
            .FirstOrDefault(u => u.Force == force && u.Length == length)
            ?? throw new InvalidDataException($"MS1802 Unsupported units {force} {length}.");

    public double Stress => NewtonsPerForce / (MetresPerLength * MetresPerLength);
    public double UnitWeight => Stress / MetresPerLength;
}
