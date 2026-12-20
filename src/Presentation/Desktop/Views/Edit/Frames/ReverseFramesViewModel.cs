using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ReverseFramesViewModel : GeometryViewModelBase<FrameObject>
{
    public ReverseFramesViewModel(FormContext context) : base(context, "frames")
    {
        Refresh();
    }

    public override string Help => "Swaps ends I and J of the selected frames. Releases, offsets and loads move with the ends, so the structure behaves the same.";

    protected override IEnumerable<IModelCommand> Edits() => Targets.Select(t => new ReverseFrame(t.Id));
}
