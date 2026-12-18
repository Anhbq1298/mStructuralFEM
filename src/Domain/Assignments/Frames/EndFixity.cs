namespace Structural.Core.Domain;

// Null means tied, zero means free, a positive value is spring stiffness in SI.
public readonly record struct EndFixity(double? P = null, double? V2 = null, double? V3 = null,
    double? T = null, double? M2 = null, double? M3 = null)
{
    public double?[] Components() => [P, V2, V3, T, M2, M3];
}
