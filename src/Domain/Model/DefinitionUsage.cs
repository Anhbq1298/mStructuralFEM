using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Finds what refers to a shared definition.</summary>
public static class DefinitionUsage
{
    public static ImmutableArray<ObjectRef> Find(PhysicalModel model, DefinitionKind kind, string name)
    {
        var d = model.Definitions;
        static ObjectRef At(IStructuralObject item) => new(item.GetType().Name, item.Label, item.Story.Value, item.Id);
        IEnumerable<ObjectRef> found = kind switch
        {
            DefinitionKind.Material => d.FrameSections.Where(s => s.Material.Value == name)
                .Select(s => new ObjectRef("FrameSection", s.Id.Value))
                .Concat(d.ShellSections.Where(s => s.Material.Value == name).Select(s => new ObjectRef("ShellSection", s.Id.Value))),
            DefinitionKind.FrameSection => model.Frames.Where(f => f.Section.Value == name).Select(f => At(f)),
            DefinitionKind.ShellSection => model.Areas.Where(a => a.Section.Value == name).Select(a => At(a)),
            DefinitionKind.LinkProperty => model.Links.IsDefault ? [] : model.Links.Where(l => l.Property == name).Select(l => At(l)),
            DefinitionKind.Diaphragm => model.Points.Where(p => p.Diaphragm == name).Select(p => At(p))
                .Concat(model.Areas.Where(a => a.Diaphragm == name).Select(a => At(a)))
                .Concat((model.Loads?.Diaphragm ?? []).Where(l => l.Diaphragm == name).Select(l => new ObjectRef("DiaphragmLoad", name, l.Story.Value, l.Id))),
            DefinitionKind.GridSystem => [],
            DefinitionKind.Group => model.Objects().Where(o => o.Groups.Contains(name)).Select(At),
            DefinitionKind.Story => model.Objects().Where(o => o.Story.Value == name).Select(At)
                .Concat(d.Stories.Where(s => s.SimilarTo?.Value == name).Select(s => new ObjectRef("Story", s.Id.Value)))
                .Concat((model.Loads?.Diaphragm ?? []).Where(l => l.Story.Value == name).Select(l => new ObjectRef("DiaphragmLoad", l.Diaphragm, name, l.Id))),
            DefinitionKind.LoadPattern => PatternUses(model, new(name)),
            DefinitionKind.UniformLoadSet => (model.Loads?.AreaLoadSets ?? []).Where(l => l.LoadSet == name)
                .Select(l => At(model.Areas.First(a => a.Id == l.Target))),
            DefinitionKind.SpectrumFunction => Cases(d).Where(c => c.Options is ResponseSpectrumOptions r && r.Spectra.Any(s => s.Function == name))
                .Select(c => new ObjectRef("LoadCase", c.Name)),
            DefinitionKind.LoadCase => Cases(d).Where(c => c.Name != name && (c.Stiffness.Case == name || c.Options is ResponseSpectrumOptions r && r.ModalCase == name ||
                    c.Options is NonlinearStaticOptions n && n.ContinueFrom == name)).Select(c => new ObjectRef("LoadCase", c.Name))
                .Concat(Combinations(d).Where(c => c.Terms.Any(t => !t.Nested && t.Name == name)).Select(c => new ObjectRef("Combination", c.Name))),
            DefinitionKind.Combination => Combinations(d).Where(c => c.Terms.Any(t => t.Nested && t.Name == name))
                .Select(c => new ObjectRef("Combination", c.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return [.. found.Select(r => Shown(d, r))];
    }

    // Messages show names, not keys.
    private static ObjectRef Shown(Definitions d, ObjectRef item)
    {
        var kind = item.Kind == "DiaphragmLoad" ? DefinitionKind.Diaphragm : Enum.TryParse<DefinitionKind>(item.Kind, out var found) ? found : (DefinitionKind?)null;
        return item with
        {
            Label = kind is { } k ? d.NameOf(k, item.Label) : item.Label,
            Story = item.Story is { } story ? d.NameOf(DefinitionKind.Story, story) : item.Story
        };
    }

    private static ImmutableArray<LoadCaseDefinition> Cases(Definitions d) => d.Cases.IsDefault ? [] : d.Cases;

    private static ImmutableArray<CombinationDefinition> Combinations(Definitions d) => d.Combinations.IsDefault ? [] : d.Combinations;

    private static IEnumerable<ObjectRef> PatternUses(PhysicalModel model, LoadPatternId pattern)
    {
        var d = model.Definitions;
        if (model.GravityPattern == pattern) yield return new("Document", "Gravity pattern");
        foreach (var load in (model.Loads?.ObjectLoads() ?? []).OfType<IPatternLoad>().Where(l => l.Pattern == pattern))
        {
            yield return new(load.GetType().Name, load.Id.Value.ToString(), Id: load.Id);
        }
        foreach (var load in (model.Loads?.Diaphragm ?? []).Where(l => l.Pattern == pattern))
        {
            yield return new("DiaphragmLoad", load.Diaphragm, load.Story.Value, load.Id);
        }
        foreach (var set in (d.LoadSets.IsDefault ? [] : d.LoadSets).Where(s => s.Rows.Any(r => r.Pattern == pattern))) yield return new("UniformLoadSet", set.Name);
        foreach (var item in Cases(d).Where(c => c.Loads.OfType<PatternCaseLoad>().Any(l => l.Pattern == pattern))) yield return new("LoadCase", item.Name);
        if (d.PDelta?.Loads.Any(l => l.Pattern == pattern) == true) yield return new("PDelta", "Preset");
        if (d.MassSource is { Loads.IsDefault: false } source && source.Loads.Any(l => l.Pattern == pattern)) yield return new("MassSource", source.Name);
    }
}
