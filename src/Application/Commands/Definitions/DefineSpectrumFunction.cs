using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineSpectrumFunction(SpectrumFunction Value) : DefinitionCommand
{
    public override string Name => nameof(DefineSpectrumFunction);
    protected override PhysicalModel Change(PhysicalModel d) =>
        d with { Definitions = d.Definitions with { Spectra = Put(d.Definitions.Spectra, Value, x => x.Name) } };
}
