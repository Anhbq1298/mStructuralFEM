namespace Structural.Core.Domain;

/// <summary>Added joint mass in global axes. kg and kg m2.</summary>
public sealed record PointMass(double MX = 0, double MY = 0, double MZ = 0, double IX = 0, double IY = 0, double IZ = 0)
{
    public double[] Components() => [MX, MY, MZ, IX, IY, IZ];
}
