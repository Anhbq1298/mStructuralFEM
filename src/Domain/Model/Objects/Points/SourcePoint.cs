namespace Structural.Core.Domain;

// Source values only. Null means the export did not establish a value.
public sealed record SourcePoint(V3 PositionM, Restraint? Restraints, bool? UserJoint, string? Diaphragm);
