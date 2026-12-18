using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public sealed record SourceFrame(ObjectId I, ObjectId J, FrameSectionId Section, FrameRole Role,
    int? CardinalPoint, double? LocalAxisDegrees, double? MaxStationSpacingM, int? MinimumStations,
    bool? AutoMesh, bool? MeshAtIntersections, EndReleases? Releases, double? MassModifier,
    double? WeightModifier, string? Pier, string? Spandrel);
