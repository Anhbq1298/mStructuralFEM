using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineLoadPattern(LoadPattern Value) : DefinitionCommand
{
    public override string Name => nameof(DefineLoadPattern);
    protected override PhysicalModel Change(PhysicalModel d) =>
        d with { Definitions = d.Definitions with { LoadPatterns = Put(d.Definitions.LoadPatterns, Value, x => x.Id.Value) } };
}
