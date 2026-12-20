namespace Structural.Core.Domain;

/// <summary>Springs from one analytical node to the ground.</summary>
public sealed record JointSpring(string Id, int Node, PointSprings Stiffness) : IAnalyticalElement;
