using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineGroup(GroupDefinition Value) : DefinitionCommand
{
    public override string Name => nameof(DefineGroup);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        // Adopt names used before the list existed, so that they stay defined.
        var known = d.Definitions.Groups.IsDefault
            ? [.. d.Objects().SelectMany(o => o.Groups).Distinct()
                .Order(StringComparer.Ordinal).Select(name => new GroupDefinition(name))]
            : d.Definitions.Groups;
        return d with { Definitions = d.Definitions with { Groups = Put(known, Value, x => x.Name) } };
    }
}
