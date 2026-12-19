using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefinePDelta(PDeltaOptions? Value) : DefinitionCommand
{
    public override string Name => nameof(DefinePDelta);
    protected override PhysicalModel Change(PhysicalModel d) => d with { Definitions = d.Definitions with { PDelta = Value } };
}
