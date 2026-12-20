using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineCombination(CombinationDefinition Value) : DefinitionCommand
{
    public override string Name => nameof(DefineCombination);
    protected override PhysicalModel Change(PhysicalModel d) =>
        d with { Definitions = d.Definitions with { Combinations = Put(d.Definitions.Combinations, Value, x => x.Name) } };
}
