namespace Structural.Core.Domain;

public readonly record struct AreaAssignments(double MembraneScale, double BendingScale,
    string? Diaphragm, string? Pier, string? Spandrel);
