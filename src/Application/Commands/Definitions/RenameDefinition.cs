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
                Areas = [.. d.Areas.Select(x => x with { Diaphragm = SwapOptional(x.Diaphragm) })] },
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
                Links = d.Links.IsDefault ? d.Links : [.. d.Links.Select(x => x with { Story = new(Swap(x.Story.Value)) })] },
            DefinitionKind.LoadPattern => d with {
                Definitions = s with { LoadPatterns = Edit(s.LoadPatterns, x => x.Id.Value, x => x with { Id = new(To) }) },
                GravityPattern = new(Swap(d.GravityPattern.Value)) },
            _ => throw new InvalidDataException("Unknown definition kind.")
        };
        return found ? next : throw new InvalidDataException($"Unknown {Kind} {From}.");
    }
}
