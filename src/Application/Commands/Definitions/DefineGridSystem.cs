using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineGridSystem(GridSystem Value) : DefinitionCommand
{
    public override string Name => nameof(DefineGridSystem);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        return d with { Definitions = d.Definitions with { Grids = Put(d.Definitions.Grids, Value, x => x.Name) } };
    }
}
