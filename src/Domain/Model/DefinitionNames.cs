using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Finds the name of a definition and the definition of a name.</summary>
public static class DefinitionNames
{
    public static string NameOf(this Definitions d, DefinitionKind kind, string key) =>
        (d.Names.IsDefault ? null : d.Names.FirstOrDefault(n => n.Kind == kind && n.Key == key))?.Name ?? key;

    public static string NameOf(this Definitions d, StoryId id) => d.NameOf(DefinitionKind.Story, id.Value);

    public static string NameOf(this Definitions d, LoadPatternId id) => d.NameOf(DefinitionKind.LoadPattern, id.Value);

    public static string NameOf(this Definitions d, MaterialId id) => d.NameOf(DefinitionKind.Material, id.Value);

    public static string NameOf(this Definitions d, FrameSectionId id) => d.NameOf(DefinitionKind.FrameSection, id.Value);

    public static string NameOf(this Definitions d, ShellSectionId id) => d.NameOf(DefinitionKind.ShellSection, id.Value);

    /// <summary>The key of the definition shown by this name, or null.</summary>
    public static string? KeyOf(this Definitions d, DefinitionKind kind, string name) => d.Keys(kind).FirstOrDefault(key => d.NameOf(kind, key) == name);

    /// <summary>A key for a new definition. It is the name itself, unless an older definition still holds that key.</summary>
    public static string NewKey(this Definitions d, DefinitionKind kind, string name)
    {
        var keys = d.Keys(kind).SelectMany(k => new[] { k, d.NameOf(kind, k) }).ToHashSet(StringComparer.Ordinal);
        if (!keys.Contains(name)) return name;
        int i = 2;
        while (keys.Contains($"{name}~{i}")) i++;
        return $"{name}~{i}";
    }

    public static IEnumerable<string> Keys(this Definitions d, DefinitionKind kind)
    {
        static IEnumerable<T> All<T>(ImmutableArray<T> items) => items.IsDefault ? [] : items;
        return kind switch
        {
            DefinitionKind.Material => d.Materials.Select(x => x.Id.Value),
            DefinitionKind.FrameSection => d.FrameSections.Select(x => x.Id.Value),
            DefinitionKind.ShellSection => d.ShellSections.Select(x => x.Id.Value),
            DefinitionKind.LinkProperty => All(d.LinkProperties).Select(x => x.Name),
            DefinitionKind.Diaphragm => All(d.Diaphragms).Select(x => x.Name),
            DefinitionKind.GridSystem => All(d.Grids).Select(x => x.Name),
            DefinitionKind.Group => All(d.Groups).Select(x => x.Name),
            DefinitionKind.Story => d.Stories.Select(x => x.Id.Value),
            DefinitionKind.LoadPattern => d.LoadPatterns.Select(x => x.Id.Value),
            DefinitionKind.UniformLoadSet => All(d.LoadSets).Select(x => x.Name),
            DefinitionKind.SpectrumFunction => All(d.Spectra).Select(x => x.Name),
            DefinitionKind.LoadCase => All(d.Cases).Select(x => x.Name),
            DefinitionKind.Combination => All(d.Combinations).Select(x => x.Name),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
