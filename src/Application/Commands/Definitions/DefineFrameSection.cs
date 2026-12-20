using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineFrameSection(FrameSection Value) : DefinitionCommand
{
    public override string Name => nameof(DefineFrameSection);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        return d with { Definitions = d.Definitions with { FrameSections = Put(d.Definitions.FrameSections, Value, x => x.Id.Value) } };
    }
}
