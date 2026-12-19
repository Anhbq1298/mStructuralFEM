using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class JoinFramesViewModel : GeometryViewModelBase<FrameObject>
{
    public JoinFramesViewModel(FormContext context) : base(context, "frames")
    {
        Refresh();
    }

    public override string Help => "Joins the selected frames into one. They must touch end to end on a straight line with the same section and assignments.";
    public override string? Blocked => base.Blocked ?? (Targets.Length < 2 ? "Select at least two frames." : null);

    protected override IEnumerable<IModelCommand> Edits() => [new JoinFrames(Chosen)];
}
