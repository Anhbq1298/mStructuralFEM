using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ExtendFramesViewModel : GeometryViewModelBase<FrameObject>
{
    public ExtendFramesViewModel(FormContext context) : base(context, "frames")
    {
        End = Add(new ChoiceField("End to move", [new("End I", false), new("End J", true)], true));
        Way = Add(new ChoiceField("Move to", [new("A distance", false), new("The frame selected last", true)], false));
        Distance = Add(new NumericField("Distance, negative to trim", Dimension.Distance, context.Units, initial: 0.5));
        Refresh();
    }

    public ChoiceField End { get; }
    public ChoiceField Way { get; }
    public NumericField Distance { get; }
    public override string Help => "Moves one end along the frame. A positive distance extends it and a negative distance trims it. Extending to a frame moves the end to where the two lines meet.";
    public override string? Blocked => base.Blocked ?? (Way.Get<bool>() && Targets.Length < 2 ? "Select the frames to move, then the frame to reach." : null);

    protected override void FieldEdited() => Distance.IsEnabled = !Way.Get<bool>();

    protected override IEnumerable<IModelCommand> Edits()
    {
        bool j = End.Get<bool>();
        return Way.Get<bool>() ? Chosen[..^1].Select(id => (IModelCommand)new ExtendFrameTo(id, j, Chosen[^1]))
            : Targets.Select(t => (IModelCommand)new ExtendFrame(t.Id, j, Distance.Value!.Value));
    }
}
