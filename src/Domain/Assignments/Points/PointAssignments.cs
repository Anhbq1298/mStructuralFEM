namespace Structural.Core.Domain;

public readonly record struct PointAssignments(Restraint Restraints, string? Diaphragm,
    PointSprings? Springs = null, PointMass? Mass = null);
