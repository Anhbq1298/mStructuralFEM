namespace Structural.Core.Domain;

public sealed record BucklingOptions(int Modes, double Tolerance) : ICaseOptions;
