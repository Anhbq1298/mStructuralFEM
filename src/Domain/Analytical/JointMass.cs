namespace Structural.Core.Domain;

/// <summary>Mass added to one analytical node. It takes part in modes and has no weight.</summary>
public sealed record JointMass(int Node, PointMass Mass);
