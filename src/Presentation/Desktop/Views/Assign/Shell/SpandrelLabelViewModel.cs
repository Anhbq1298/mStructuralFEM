using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class SpandrelLabelViewModel(FormContext context) : ShellLabelViewModelBase(context, "Spandrel label", a => a.Spandrel)
{
    protected override IEnumerable<IModelCommand> For(AreaObject target)
    {
        var (name, changed) = Draft(target);
        return changed ? [new AssignAreaLabels(target.Id, target.Pier, name)] : [];
    }
}
