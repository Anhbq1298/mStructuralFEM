namespace Structural.Core.Domain;

/// <summary>Period in s and acceleration in the unit of the case factor.</summary>
public sealed record SpectrumPoint(double Period, double Acceleration);
