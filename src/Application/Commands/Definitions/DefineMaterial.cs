using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineMaterial(Material Value) : DefinitionCommand
{
    public override string Name => nameof(DefineMaterial);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        return d with { Definitions = d.Definitions with { Materials = Put(d.Definitions.Materials, Value, x => x.Id.Value) } };
    }
}
