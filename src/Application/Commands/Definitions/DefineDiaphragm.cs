using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DefineDiaphragm(DiaphragmDefinition Value) : DefinitionCommand
{
    public override string Name => nameof(DefineDiaphragm);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        // Adopt names used before the list existed, so that they stay defined.
        var known = d.Definitions.Diaphragms.IsDefault
            ? [.. d.Points.Select(p => p.Diaphragm).Concat(d.Areas.Select(a => a.Diaphragm)).OfType<string>().Distinct()
                .Order(StringComparer.Ordinal).Select(name => new DiaphragmDefinition(name))]
            : d.Definitions.Diaphragms;
        return d with { Definitions = d.Definitions with { Diaphragms = Put(known, Value, x => x.Name) } };
    }
}
