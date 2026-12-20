using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineShellSection(ShellSection Value) : DefinitionCommand
{
    public override string Name => nameof(DefineShellSection);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        return d with { Definitions = d.Definitions with { ShellSections = Put(d.Definitions.ShellSections, Value, x => x.Id.Value) } };
    }
}
