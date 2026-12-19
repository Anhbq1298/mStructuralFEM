using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineMassSource(MassSource Value) : DefinitionCommand
{
    public override string Name => nameof(DefineMassSource);
    protected override PhysicalModel Change(PhysicalModel d) => d with { Definitions = d.Definitions with { MassSource = Value } };
}
