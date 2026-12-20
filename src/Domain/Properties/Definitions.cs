using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record Definitions(ImmutableArray<Material> Materials, ImmutableArray<FrameSection> FrameSections,
    ImmutableArray<ShellSection> ShellSections, ImmutableArray<StoryDefinition> Stories,
    ImmutableArray<LoadPattern> LoadPatterns, MassSource MassSource)
{
    // An absent list means the document predates it. Names are then accepted without a definition.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<DiaphragmDefinition> Diaphragms { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<LinkProperty> LinkProperties { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<GridSystem> Grids { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<GroupDefinition> Groups { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<UniformLoadSet> LoadSets { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<SpectrumFunction> Spectra { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<LoadCaseDefinition> Cases { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<CombinationDefinition> Combinations { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PDeltaOptions? PDelta { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MeshSettings? Mesh { get; init; }

    /// <summary>Names that differ from their keys. A definition without an entry is shown by its key.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<DefinitionName> Names { get; init; }
}
