using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineLinkProperty(LinkProperty Value) : DefinitionCommand
{
    public override string Name => nameof(DefineLinkProperty);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        return d with { Definitions = d.Definitions with { LinkProperties = Put(d.Definitions.LinkProperties, Value, x => x.Name) } };
    }
}
