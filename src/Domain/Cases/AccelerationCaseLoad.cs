namespace Structural.Core.Domain;

/// <summary>Unit acceleration is 1 m/s2 or 1 rad/s2.</summary>
public sealed record AccelerationCaseLoad(AccelerationDirection Direction, double Factor) : ICaseLoad;
