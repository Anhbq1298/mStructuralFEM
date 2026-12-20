using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class FrameStationsViewModel : AssignmentViewModelBase<FrameObject>
{
    public FrameStationsViewModel(FormContext context) : base(context, "frames")
    {
        Count = Add(new NumericField("Number of stations", Dimension.None, context.Units,
            v => v % 1 == 0 && v is >= 2 and <= 10001 ? null : "Enter a whole number from 2 to 10001."));
        Refresh();
    }

    public NumericField Count { get; }
    public override string Help => "Points along the frame where forces are reported, ends included. They are not mesh nodes. " +
        "Maximum spacing is not available yet.";

    protected override void LoadFields() => Load(Count, f => (double?)FrameSettings.Of(f).Stations?.Count);

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = FrameSettings.Of(target);
        return !Count.IsEdited || Count.Value is not { } n || own.Stations?.Count == (int)n ? []
            : [new AssignFrameSettings(target.Id, own with { Stations = new((int)n) })];
    }
}
