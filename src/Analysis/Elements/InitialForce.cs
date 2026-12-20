namespace Structural.Analysis.Elements;

/// <summary>Force that an element holds before it moves sideways. Tension is positive. A frame has F11 in N, a shell has all three in N/m along its local axes.</summary>
public readonly record struct InitialForce(double F11, double F22 = 0, double F12 = 0);
