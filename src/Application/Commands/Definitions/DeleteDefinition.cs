using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record DeleteDefinition(DefinitionKind Kind, string Key) : DefinitionCommand
{
    public override string Name => nameof(DeleteDefinition);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var used = DefinitionUsage.Find(d, Kind, Key);
        if (used.Length > 0)
        {
            var names = string.Join(", ", used.Take(5).Select(r => r.Label));
            throw new InvalidDataException($"{Kind} {d.Definitions.NameOf(Kind, Key)} is used by {used.Length} item(s): {names}. Replace them first.");
        }
        ImmutableArray<T> Drop<T>(ImmutableArray<T> items, Func<T, string> name) where T : class
        {
            var item = items.IsDefault ? null : items.FirstOrDefault(x => name(x) == Key);
            return item == null ? throw new InvalidDataException($"Unknown {Kind} {Key}.") : items.Remove(item);
        }
        var s = d.Definitions with { Names = Without(d.Definitions.Names, Kind, Key) };
        return d with
        {
            Definitions = Kind switch
            {
                DefinitionKind.Material => s with { Materials = Drop(s.Materials, x => x.Id.Value) },
                DefinitionKind.FrameSection => s with { FrameSections = Drop(s.FrameSections, x => x.Id.Value) },
                DefinitionKind.ShellSection => s with { ShellSections = Drop(s.ShellSections, x => x.Id.Value) },
                DefinitionKind.LinkProperty => s with { LinkProperties = Drop(s.LinkProperties, x => x.Name) },
                DefinitionKind.Diaphragm => s with { Diaphragms = Drop(s.Diaphragms, x => x.Name) },
                DefinitionKind.GridSystem => s with { Grids = Drop(s.Grids, x => x.Name) },
                DefinitionKind.Group => s with { Groups = Drop(s.Groups, x => x.Name) },
                DefinitionKind.Story => s with { Stories = Drop(s.Stories, x => x.Id.Value) },
                DefinitionKind.LoadPattern => s with { LoadPatterns = Drop(s.LoadPatterns, x => x.Id.Value) },
                DefinitionKind.UniformLoadSet => s with { LoadSets = Drop(s.LoadSets, x => x.Name) },
                DefinitionKind.SpectrumFunction => s with { Spectra = Drop(s.Spectra, x => x.Name) },
                DefinitionKind.LoadCase => s with { Cases = Drop(s.Cases, x => x.Name) },
                DefinitionKind.Combination => s with { Combinations = Drop(s.Combinations, x => x.Name) },
                _ => throw new InvalidDataException("Unknown definition kind.")
            }
        };
    }
}
