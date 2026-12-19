using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Renames a definition and every reference to it in one step.</summary>
public sealed record RenameDefinition(DefinitionKind Kind, string From, string To) : DefinitionCommand
{
    public override string Name => nameof(RenameDefinition);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (string.IsNullOrWhiteSpace(To))
        {
            throw new InvalidDataException("Enter a name.");
        }
        bool found = false;
        string Swap(string name) => name == From ? To : name;
        string? SwapOptional(string? name) => name == From ? To : name;
        ImmutableArray<T> Edit<T>(ImmutableArray<T> items, Func<T, string> name, Func<T, T> rename)
        {
            if (items.IsDefault)
            {
                return items;
            }
            if (From != To && items.Any(x => name(x) == To))
            {
                throw new InvalidDataException($"{Kind} {To} already exists.");
            }
            found |= items.Any(x => name(x) == From);
            return [.. items.Select(x => name(x) == From ? rename(x) : x)];
        }
        var s = d.Definitions;
        var next = Kind switch
        {
            DefinitionKind.Material => d with { Definitions = s with {
                Materials = Edit(s.Materials, x => x.Id.Value, x => x with { Id = new(To) }),
                FrameSections = [.. s.FrameSections.Select(x => x with { Material = new(Swap(x.Material.Value)) })],
                ShellSections = [.. s.ShellSections.Select(x => x with { Material = new(Swap(x.Material.Value)) })] } },
            DefinitionKind.FrameSection => d with {
                Definitions = s with { FrameSections = Edit(s.FrameSections, x => x.Id.Value, x => x with { Id = new(To) }) },
                Frames = [.. d.Frames.Select(x => x with { Section = new(Swap(x.Section.Value)) })] },
            DefinitionKind.ShellSection => d with {
                Definitions = s with { ShellSections = Edit(s.ShellSections, x => x.Id.Value, x => x with { Id = new(To) }) },
                Areas = [.. d.Areas.Select(x => x.Section.Value == From ? x with { Section = new(To) } : x)] },
            DefinitionKind.LinkProperty => d with {
                Definitions = s with { LinkProperties = Edit(s.LinkProperties, x => x.Name, x => x with { Name = To }) },
                Links = d.Links.IsDefault ? d.Links : [.. d.Links.Select(x => x with { Property = Swap(x.Property) })] },
            DefinitionKind.Diaphragm => d with {
                Definitions = s with { Diaphragms = Edit(s.Diaphragms, x => x.Name, x => x with { Name = To }) },
                Points = [.. d.Points.Select(x => x with { Diaphragm = SwapOptional(x.Diaphragm) })],
                Areas = [.. d.Areas.Select(x => x with { Diaphragm = SwapOptional(x.Diaphragm) })],
                Loads = d.Loads == null ? null : d.Loads with { Diaphragm = [.. d.Loads.Diaphragm.Select(x => x with { Diaphragm = Swap(x.Diaphragm) })] } },
            DefinitionKind.GridSystem => d with { Definitions = s with {
                Grids = Edit(s.Grids, x => x.Name, x => x with { Name = To }) } },
            DefinitionKind.Group => d with {
                Definitions = s with { Groups = Edit(s.Groups, x => x.Name, x => x with { Name = To }) },
                Points = [.. d.Points.Select(x => x with { Groups = [.. x.Groups.Select(Swap)] })],
                Frames = [.. d.Frames.Select(x => x with { Groups = [.. x.Groups.Select(Swap)] })],
                Areas = [.. d.Areas.Select(x => x with { Groups = [.. x.Groups.Select(Swap)] })],
                Links = d.Links.IsDefault ? d.Links : [.. d.Links.Select(x => x with { Groups = [.. x.Groups.Select(Swap)] })] },
            DefinitionKind.Story => d with {
                Definitions = s with { Stories = [.. Edit(s.Stories, x => x.Id.Value, x => x with { Id = new(To) })
                    .Select(x => x.SimilarTo?.Value == From ? x with { SimilarTo = new StoryId(To) } : x)] },
                Points = [.. d.Points.Select(x => x with { Story = new(Swap(x.Story.Value)) })],
                Frames = [.. d.Frames.Select(x => x with { Story = new(Swap(x.Story.Value)) })],
                Areas = [.. d.Areas.Select(x => x with { Story = new(Swap(x.Story.Value)) })],
                Links = d.Links.IsDefault ? d.Links : [.. d.Links.Select(x => x with { Story = new(Swap(x.Story.Value)) })],
                Loads = d.Loads == null ? null : d.Loads with { Diaphragm = [.. d.Loads.Diaphragm.Select(x => x with { Story = new(Swap(x.Story.Value)) })] } },
            DefinitionKind.LoadPattern => PatternRename.Apply(d with { Definitions = s with {
                LoadPatterns = Edit(s.LoadPatterns, x => x.Id.Value, x => x with { Id = new(To) }) } }, new(From), new(To)),
            DefinitionKind.UniformLoadSet => d with {
                Definitions = s with { LoadSets = Edit(s.LoadSets, x => x.Name, x => x with { Name = To }) },
                Loads = d.Loads == null ? null : d.Loads with { AreaLoadSets = [.. d.Loads.AreaLoadSets.Select(x => x with { LoadSet = Swap(x.LoadSet) })] } },
            DefinitionKind.SpectrumFunction => d with { Definitions = s with {
                Spectra = Edit(s.Spectra, x => x.Name, x => x with { Name = To }),
                Cases = s.Cases.IsDefault ? s.Cases : [.. s.Cases.Select(c => c.Options is ResponseSpectrumOptions r
                    ? c with { Options = r with { Spectra = [.. r.Spectra.Select(x => x with { Function = Swap(x.Function) })] } } : c)] } },
            DefinitionKind.LoadCase => d with { Definitions = s with {
                Cases = s.Cases.IsDefault ? s.Cases : [.. Edit(s.Cases, x => x.Name, x => x with { Name = To }).Select(c => c with
                {
                    Stiffness = c.Stiffness with { Case = SwapOptional(c.Stiffness.Case) },
                    Options = c.Options switch
                    {
                        ResponseSpectrumOptions r => r with { ModalCase = Swap(r.ModalCase) },
                        NonlinearStaticOptions n => n with { ContinueFrom = SwapOptional(n.ContinueFrom) },
                        _ => c.Options
                    }
                })],
                Combinations = s.Combinations.IsDefault ? s.Combinations : [.. s.Combinations.Select(c => c with {
                    Terms = [.. c.Terms.Select(t => t.Nested ? t : t with { Name = Swap(t.Name) })] })] } },
            DefinitionKind.Combination => d with { Definitions = s with {
                Combinations = s.Combinations.IsDefault ? s.Combinations : [.. Edit(s.Combinations, x => x.Name, x => x with { Name = To }).Select(c => c with {
                    Terms = [.. c.Terms.Select(t => t.Nested ? t with { Name = Swap(t.Name) } : t)] })] } },
            _ => throw new InvalidDataException("Unknown definition kind.")
        };
        return found ? next : throw new InvalidDataException($"Unknown {Kind} {From}.");
    }
}
