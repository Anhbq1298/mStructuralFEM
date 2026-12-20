using Structural.Core.Diagnostics;
using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class FrameConcentratedLoadViewModel : FrameLoadViewModelBase
{
    public FrameConcentratedLoadViewModel(FormContext context) : base(context, Dimension.Load, Dimension.Moment) => Refresh();

    public override string Help => "Up to four loads along each selected frame. Gravity is positive downward and global Z is positive upward. " +
        "Replace and Delete act on concentrated loads of this type in this pattern. Distributed loads stay.";
    protected override string? MagnitudeError => RowError() ?? AssignFrameLoadPoints.Problem(Ordinates);

    protected override IEnumerable<IObjectLoad> Matching(LoadAssignments loads) =>
        loads.FrameConcentrated.Where(l => l.Pattern == PatternId && l.Moment == IsMoment);

    protected override string Describe(IObjectLoad load)
    {
        var x = (FrameConcentratedLoad)load;
        return $"{Show(x.Value)} at {x.Position:0.###}, {x.Direction}";
    }

    protected override ImmutableArray<IModelCommand> Commands() =>
        [new AssignFrameLoadPoints(TargetIds, PatternId, Mode.Get<LoadEditMode>(), Direction.Get<LoadDirection>(), Deleting ? [] : Ordinates, IsAbsolute, IsMoment)];
}
