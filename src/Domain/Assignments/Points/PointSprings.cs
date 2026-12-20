namespace Structural.Core.Domain;

/// <summary>Uncoupled linear springs to ground in global axes. N/m and N m/rad.</summary>
public sealed record PointSprings(double KX = 0, double KY = 0, double KZ = 0, double KRX = 0, double KRY = 0, double KRZ = 0)
{
    public double[] Components() => [KX, KY, KZ, KRX, KRY, KRZ];
}
