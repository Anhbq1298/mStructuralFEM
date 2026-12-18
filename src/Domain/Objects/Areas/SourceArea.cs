using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record SourceArea(ImmutableArray<ObjectId> Corners, ShellSectionId Section, bool IsWall,
    string? Diaphragm, string? DiaphragmType, string? Pier, string? Spandrel, double? LocalAxisDegrees,
    string? MeshType, bool? AddRestraint, string? CardinalPoint, bool? TransformStiffnessForOffsets,
    double? MassModifier, double? WeightModifier, bool? OneWayLoadDistribution);
