using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class PierLabelViewModel(FormContext context) : ShellLabelViewModelBase(context, "Pier label", a => a.Pier)
{
    protected override IEnumerable<IModelCommand> For(AreaObject target)
    {
        var (name, changed) = Draft(target);
        return changed ? [new AssignAreaLabels(target.Id, name, target.Spandrel)] : [];
    }
}
