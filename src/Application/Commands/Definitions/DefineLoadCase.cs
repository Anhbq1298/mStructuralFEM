using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineLoadCase(LoadCaseDefinition Value) : DefinitionCommand
{
    public override string Name => nameof(DefineLoadCase);
    protected override PhysicalModel Change(PhysicalModel d) =>
        d with { Definitions = d.Definitions with { Cases = Put(d.Definitions.Cases, Value, x => x.Name) } };
}
