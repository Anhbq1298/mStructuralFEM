namespace Structural.Core.Domain;

/// <summary>Section-level factors. They multiply the factors assigned to the object.</summary>
public sealed record FrameModifiers(double Area = 1, double As2 = 1, double As3 = 1, double J = 1, double I22 = 1,
    double I33 = 1, double Mass = 1, double Weight = 1)
{
    public double[] Components() => [Area, As2, As3, J, I22, I33, Mass, Weight];
}
