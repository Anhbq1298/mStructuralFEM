using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed record ModelRow(IStructuralObject Item, string Kind, string Story)
{
    public string Caption => $"{Item.Label}     {Kind}   \u00B7   {Story}";
}
