using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public readonly record struct MaterialId(string Value);
public readonly record struct FrameSectionId(string Value);
public readonly record struct ShellSectionId(string Value);
public readonly record struct StoryId(string Value);
public readonly record struct LoadPatternId(string Value);

public enum MaterialKind { Concrete, Steel, Rebar, Tendon, Other }
public enum ShellModelingType { Membrane, ShellThin, ShellThick, Layered }
public enum SlabKind { Slab, Drop, Stiff, Ribbed, Waffle, Mat, Footing }
public enum DeckKind { Filled, Unfilled, SolidSlab }
public enum FrameRole { Column, Beam, Brace, Null }
public enum LoadPatternType { Dead, SuperDead, Live, ReducibleLive, RoofLive, Wind, Seismic, Snow, Notional }

public sealed record Material(MaterialId Id, MaterialKind Kind, double E, double Nu, double WeightDensity,
    double MassDensity, double? Fc = null, double? Fy = null, double? Fu = null);

[JsonDerivedType(typeof(RectangleSection), "Rectangle")]
[JsonDerivedType(typeof(GeneralSection), "General")]
public abstract record FrameSection(FrameSectionId Id, MaterialId Material);

public sealed record RectangleSection(FrameSectionId Id, MaterialId Material, double Width, double Depth)
    : FrameSection(Id, Material);

public sealed record GeneralSection(FrameSectionId Id, MaterialId Material, double Area, double As2,
    double As3, double J, double I22, double I33) : FrameSection(Id, Material);

[JsonDerivedType(typeof(SlabSection), "Slab")]
[JsonDerivedType(typeof(DeckSection), "Deck")]
[JsonDerivedType(typeof(WallSection), "Wall")]
public abstract record ShellSection(ShellSectionId Id, MaterialId Material, double Thickness, ShellModelingType Modeling);

public sealed record SlabSection(ShellSectionId Id, MaterialId Material, double Thickness,
    ShellModelingType Modeling = ShellModelingType.ShellThin, SlabKind Kind = SlabKind.Slab)
    : ShellSection(Id, Material, Thickness, Modeling);

public sealed record DeckSection(ShellSectionId Id, MaterialId Material, double Thickness,
    DeckKind Kind = DeckKind.Filled, ShellModelingType Modeling = ShellModelingType.Membrane)
    : ShellSection(Id, Material, Thickness, Modeling);

public sealed record WallSection(ShellSectionId Id, MaterialId Material, double Thickness,
    ShellModelingType Modeling = ShellModelingType.ShellThin) : ShellSection(Id, Material, Thickness, Modeling);

public sealed record StoryDefinition(StoryId Id, double Elevation, double Height, bool IsMaster = false,
    StoryId? SimilarTo = null);

public sealed record LoadPattern(LoadPatternId Id, LoadPatternType Type, double SelfWeightMultiplier);
public sealed record MassSource(string Name, bool IncludeElements = true, bool LateralOnly = true);

public sealed record Definitions(ImmutableArray<Material> Materials, ImmutableArray<FrameSection> FrameSections,
    ImmutableArray<ShellSection> ShellSections, ImmutableArray<StoryDefinition> Stories,
    ImmutableArray<LoadPattern> LoadPatterns, MassSource MassSource);

[Flags]
public enum Restraint { Free = 0, U1 = 1, U2 = 2, U3 = 4, R1 = 8, R2 = 16, R3 = 32, Fixed = 63 }

public abstract record StructuralObject(ObjectId Id, string Label, StoryId Story)
{
    public ImmutableArray<string> Groups { get; init; } = [];
    public int SourceLine { get; init; }
}

public sealed record PointObject(ObjectId Id, string Label, StoryId Story, V3 Position,
    Restraint Restraints = Restraint.Free) : StructuralObject(Id, Label, Story)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Diaphragm { get; init; }
}

public abstract record LineObject(ObjectId Id, string Label, StoryId Story, ObjectId I, ObjectId J)
    : StructuralObject(Id, Label, Story);

public sealed record FrameObject(ObjectId Id, string Label, StoryId Story, ObjectId I, ObjectId J,
    FrameSectionId Section, FrameRole? RoleOverride = null, FrameFactors? Factors = null)
    : LineObject(Id, Label, Story, I, J)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FrameAssignments? Assignments { get; init; }

    public FrameRole Role(IReadOnlyDictionary<ObjectId, PointObject> points)
    {
        if (!points.TryGetValue(I, out var start) || !points.TryGetValue(J, out var end))
        {
            throw new InvalidDataException($"MS1202 Frame {Label} has unresolved endpoints.");
        }
        var axis = (end.Position - start.Position).Unit();
        if (RoleOverride is { } role)
        {
            return role;
        }
        if (Conventions.IsVertical(axis))
        {
            return FrameRole.Column;
        }
        return Math.Abs(axis.Z) <= Conventions.HorizontalSineTolerance ? FrameRole.Beam : FrameRole.Brace;
    }
}

[JsonDerivedType(typeof(FloorObject), "Floor")]
[JsonDerivedType(typeof(WallObject), "Wall")]
public abstract record AreaObject(ObjectId Id, string Label, StoryId Story, ImmutableArray<ObjectId> Corners,
    ShellSectionId Section) : StructuralObject(Id, Label, Story)
{
    public double MembraneScale { get; init; } = 1;
    public double BendingScale { get; init; } = 1;
}

public sealed record FloorObject(ObjectId Id, string Label, StoryId Story, ImmutableArray<ObjectId> Corners,
    ShellSectionId Section) : AreaObject(Id, Label, Story, Corners, Section)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Diaphragm { get; init; }
}

public sealed record WallObject(ObjectId Id, string Label, StoryId Story, ImmutableArray<ObjectId> Corners,
    ShellSectionId Section, string? Pier = null, string? Spandrel = null) : AreaObject(Id, Label, Story, Corners, Section);

public sealed record PhysicalModel(DocVersion Version, Definitions Definitions, LoadPatternId GravityPattern,
    ImmutableArray<PointObject> Points, ImmutableArray<FrameObject> Frames, ImmutableArray<AreaObject> Areas)
{
    // Imported subdivisions and external analysis inputs are locked to their source snapshot.
    public ImportedTopology? Imported { get; init; }
}

public sealed record ImportedSegment(string Label, ObjectId Owner, ObjectId I, ObjectId J, FrameFactors? Factors);
public sealed record ImportedTriangle(string Label, ObjectId Owner, ObjectId I, ObjectId J, ObjectId K);
public sealed record ImportedTopology(ImmutableArray<ImportedSegment> Segments, ImmutableArray<ImportedTriangle> Triangles,
    AnalysisInput? Input, string Binding);
