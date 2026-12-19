namespace Structural.Core.Domain;

/// <summary>Direction angle is counter-clockwise from global X in degrees.</summary>
public sealed record SpectrumCaseLoad(AccelerationDirection Direction, string Function, double Factor, double AngleDegrees = 0);
