using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class FrameStationsViewModel : AssignmentViewModelBase<FrameObject>
{
    private readonly StationFields stations;

    public FrameStationsViewModel(FormContext context) : base(context, "frames")
    {
        stations = new(context.Units);
        Mode = Add(stations.Mode);
        Count = Add(stations.Count);
        Refresh();
    }

    public ChoiceField Mode { get; }
    public NumericField Count { get; }
    public override string? Blocked => base.Blocked ?? stations.Error;
    public override string Help => "Points along the frame where forces are reported, ends included. They are not mesh nodes. " + StationFields.Note +
        " Maximum spacing is not available yet.";

    protected override void LoadFields()
    {
        Load(Mode, StationFields.ModeOf);
        Load(Count, StationFields.CountOf);
    }

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = FrameSettings.Of(target);
        var next = stations.For(own.Stations);
        return next == own.Stations ? [] : [new AssignFrameSettings(target.Id, own with { Stations = next })];
    }
}
