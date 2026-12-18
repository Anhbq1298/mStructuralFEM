using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignAreaBehavior(ObjectId Member, ShellSectionId Section, ShellModelingType? Behavior,
    string? Diaphragm) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignAreaBehavior);

    protected override PhysicalModel Change(PhysicalModel d)
    {
        var area = Find(d.Areas);
        var definitions = d.Definitions;
        var source = definitions.ShellSections.SingleOrDefault(s => s.Id == Section)
            ?? throw new InvalidDataException("Unknown shell section.");
        var id = Section;
        if (Behavior is { } behavior && source.Modeling != behavior)
        {
            id = new($"{Section.Value}-{behavior}");
            ShellSection derived = source switch
            {
                SlabSection slab => slab with { Id = id, Modeling = behavior },
                WallSection wall => wall with { Id = id, Modeling = behavior },
                _ => throw new InvalidDataException("Deck sections require membrane behavior.")
            };
            var existing = definitions.ShellSections.SingleOrDefault(s => s.Id == id);
            if (existing == null)
            {
                definitions = definitions with { ShellSections = definitions.ShellSections.Add(derived) };
            }
            else if (existing != derived)
            {
                throw new InvalidDataException($"A different section already uses {id.Value}.");
            }
        }
        if (area is not FloorObject && Diaphragm != null)
        {
            throw new InvalidDataException("Only floors can assign a diaphragm to their corners.");
        }
        AreaObject changed = area is FloorObject floor ? floor with { Section = id, Diaphragm = Diaphragm }
            : area with { Section = id };
        return d with { Definitions = definitions, Areas = d.Areas.Replace(area, changed) };
    }
}
