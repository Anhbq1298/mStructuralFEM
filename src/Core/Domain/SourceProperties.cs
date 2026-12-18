using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

// Source values only. Null means the export did not establish a value.
public sealed record SourcePoint(V3 PositionM, Restraint? Restraints, bool? UserJoint, string? Diaphragm);

public sealed record SourceFrame(ObjectId I, ObjectId J, FrameSectionId Section, FrameRole Role,
    int? CardinalPoint, double? LocalAxisDegrees, double? MaxStationSpacingM, int? MinimumStations,
    bool? AutoMesh, bool? MeshAtIntersections, EndReleases? Releases, double? MassModifier,
    double? WeightModifier, string? Pier, string? Spandrel);

public sealed record SourceArea(ImmutableArray<ObjectId> Corners, ShellSectionId Section, bool IsWall,
    string? Diaphragm, string? DiaphragmType, string? Pier, string? Spandrel, double? LocalAxisDegrees,
    string? MeshType, bool? AddRestraint, string? CardinalPoint, bool? TransformStiffnessForOffsets,
    double? MassModifier, double? WeightModifier, bool? OneWayLoadDistribution);

public sealed record SourceLoad(int Line, int? SetLine, string? Set, string Pattern,
    string Direction, double? NewtonsPerMetre, double? NewtonsPerSquareMetre);

public sealed record SourceObject(ObjectId Id, string Label, string Story, string? UniqueName, string? Guid,
    string? Material, SourcePoint? Point, SourceFrame? Frame, SourceArea? Area,
    ImmutableArray<SourceLoad> Loads, ImmutableArray<SourceRecord> Records,
    ImmutableArray<SourceAttribute> Assignments);

public sealed record SourceAttribute(int Line, string Key, string Value);
public sealed record SectionModifiers(double? A, double? As2, double? As3, double? J, double? I22,
    double? I33, double? F11, double? F22, double? F12, double? M11, double? M22, double? M12,
    double? V13, double? V23, double? Mass, double? Weight);
public sealed record SourceSection(string? Material, string? Shape, string? Modeling, double? WidthM,
    double? DepthM, double? ThicknessM, SectionModifiers Modifiers);
public sealed record SourceMaterial(string? Kind, double? EPa, double? Poisson, double? ThermalExpansion,
    double? WeightNPerM3, double? FcPa, double? FyPa, double? FuPa);
public sealed record SourceTerm(int Line, string Kind, string Name, double Factor);

public sealed record SourceDefinition(string Table, string Name, ImmutableArray<SourceRecord> Records,
    ImmutableArray<SourceAttribute> Attributes, SourceSection? Section, SourceMaterial? Material,
    ImmutableArray<SourceTerm> Terms);

public sealed record SourceCatalog(string SourceHash, string? ProgramVersion,
    ImmutableArray<SourceObject> Objects, ImmutableArray<SourceDefinition> Definitions,
    ImmutableArray<SourceRecord> OtherRecords, ImmutableArray<string> Diagnostics)
{
    public string Status => "Source properties only. Preview solver inputs are separate.";
}
