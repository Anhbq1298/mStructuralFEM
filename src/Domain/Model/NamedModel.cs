using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Writes the displayed names in place of the keys, for text exchange, analysis output and messages. Never store the result as the document.</summary>
public static class NamedModel
{
    public static PhysicalModel WithNames(this PhysicalModel model)
    {
        var d = model.Definitions;
        if (d.Names.IsDefaultOrEmpty) return model;
        var names = d.Names.ToDictionary(n => (n.Kind, n.Key), n => n.Name);
        string N(DefinitionKind kind, string key) => names.GetValueOrDefault((kind, key), key);
        string? Maybe(DefinitionKind kind, string? key) => key == null ? null : N(kind, key);
        StoryId Story(StoryId id) => new(N(DefinitionKind.Story, id.Value));
        LoadPatternId Pattern(LoadPatternId id) => new(N(DefinitionKind.LoadPattern, id.Value));
        MaterialId Material(MaterialId id) => new(N(DefinitionKind.Material, id.Value));
        ImmutableArray<string> Groups(ImmutableArray<string> keys) => [.. keys.Select(k => N(DefinitionKind.Group, k))];
        static ImmutableArray<T> Each<T>(ImmutableArray<T> items, Func<T, T> change) => items.IsDefault ? items : [.. items.Select(change)];
        ICaseOptions Options(ICaseOptions options) => options switch
        {
            ResponseSpectrumOptions r => r with
            {
                ModalCase = N(DefinitionKind.LoadCase, r.ModalCase),
                Spectra = Each(r.Spectra, x => x with { Function = N(DefinitionKind.SpectrumFunction, x.Function) })
            },
            NonlinearStaticOptions n => n with { ContinueFrom = Maybe(DefinitionKind.LoadCase, n.ContinueFrom) },
            _ => options
        };
        var loads = model.Loads?.Rewrite(load => [load switch
        {
            PointForce x => x with { Pattern = Pattern(x.Pattern) },
            PointDisplacement x => x with { Pattern = Pattern(x.Pattern) },
            FrameConcentratedLoad x => x with { Pattern = Pattern(x.Pattern) },
            FrameDistributedLoad x => x with { Pattern = Pattern(x.Pattern) },
            AreaUniformLoad x => x with { Pattern = Pattern(x.Pattern) },
            AreaLoadSet x => x with { LoadSet = N(DefinitionKind.UniformLoadSet, x.LoadSet) },
            _ => load
        }]);
        return model with
        {
            GravityPattern = Pattern(model.GravityPattern),
            Points = Each(model.Points, x => x with { Story = Story(x.Story), Diaphragm = Maybe(DefinitionKind.Diaphragm, x.Diaphragm), Groups = Groups(x.Groups) }),
            Frames = Each(model.Frames, x => x with { Story = Story(x.Story), Section = new(N(DefinitionKind.FrameSection, x.Section.Value)), Groups = Groups(x.Groups) }),
            Areas = Each(model.Areas, x => x with
            {
                Story = Story(x.Story), Diaphragm = Maybe(DefinitionKind.Diaphragm, x.Diaphragm), Groups = Groups(x.Groups),
                Section = x.Section == default ? default : new(N(DefinitionKind.ShellSection, x.Section.Value))
            }),
            Links = Each(model.Links, x => x with { Story = Story(x.Story), Property = N(DefinitionKind.LinkProperty, x.Property), Groups = Groups(x.Groups) }),
            Loads = loads == null ? null : loads with
            {
                Diaphragm = Each(loads.Diaphragm, x => x with { Story = Story(x.Story), Pattern = Pattern(x.Pattern), Diaphragm = N(DefinitionKind.Diaphragm, x.Diaphragm) })
            },
            Definitions = d with
            {
                Names = default,
                Materials = Each(d.Materials, x => x with { Id = Material(x.Id) }),
                FrameSections = Each(d.FrameSections, x => x with { Id = new(N(DefinitionKind.FrameSection, x.Id.Value)), Material = Material(x.Material) }),
                ShellSections = Each(d.ShellSections, x => x with { Id = new(N(DefinitionKind.ShellSection, x.Id.Value)), Material = Material(x.Material) }),
                LinkProperties = Each(d.LinkProperties, x => x with { Name = N(DefinitionKind.LinkProperty, x.Name) }),
                Diaphragms = Each(d.Diaphragms, x => x with { Name = N(DefinitionKind.Diaphragm, x.Name) }),
                Grids = Each(d.Grids, x => x with { Name = N(DefinitionKind.GridSystem, x.Name) }),
                Groups = Each(d.Groups, x => x with { Name = N(DefinitionKind.Group, x.Name) }),
                Stories = Each(d.Stories, x => x with { Id = Story(x.Id), SimilarTo = x.SimilarTo is { } master ? Story(master) : null }),
                LoadPatterns = Each(d.LoadPatterns, x => x with { Id = Pattern(x.Id) }),
                MassSource = d.MassSource with { Loads = Each(d.MassSource.Loads, x => x with { Pattern = Pattern(x.Pattern) }) },
                LoadSets = Each(d.LoadSets, x => x with
                {
                    Name = N(DefinitionKind.UniformLoadSet, x.Name), Rows = Each(x.Rows, r => r with { Pattern = Pattern(r.Pattern) })
                }),
                Spectra = Each(d.Spectra, x => x with { Name = N(DefinitionKind.SpectrumFunction, x.Name) }),
                Cases = Each(d.Cases, x => x with
                {
                    Name = N(DefinitionKind.LoadCase, x.Name), Options = Options(x.Options),
                    Stiffness = x.Stiffness with { Case = Maybe(DefinitionKind.LoadCase, x.Stiffness.Case) },
                    Loads = Each(x.Loads, l => l is PatternCaseLoad p ? p with { Pattern = Pattern(p.Pattern) } : l)
                }),
                Combinations = Each(d.Combinations, x => x with
                {
                    Name = N(DefinitionKind.Combination, x.Name),
                    Terms = Each(x.Terms, t => t with { Name = N(t.Nested ? DefinitionKind.Combination : DefinitionKind.LoadCase, t.Name) })
                }),
                PDelta = d.PDelta == null ? null : d.PDelta with { Loads = Each(d.PDelta.Loads, x => x with { Pattern = Pattern(x.Pattern) }) }
            }
        };
    }
}
