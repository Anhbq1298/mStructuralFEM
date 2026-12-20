using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineUniformLoadSet(UniformLoadSet Value) : DefinitionCommand
{
    public override string Name => nameof(DefineUniformLoadSet);
    protected override PhysicalModel Change(PhysicalModel d) =>
        d with { Definitions = d.Definitions with { LoadSets = Put(d.Definitions.LoadSets, Value, x => x.Name) } };
}
