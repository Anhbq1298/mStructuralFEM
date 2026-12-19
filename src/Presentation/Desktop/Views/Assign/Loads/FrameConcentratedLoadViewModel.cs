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
    protected override string? MagnitudeError => RowError() ?? (Rows.Any(r => r.IsUsed) ? null : "Enter a distance and a load.");

    protected override IEnumerable<IObjectLoad> Matching(LoadAssignments loads) =>
        loads.FrameConcentrated.Where(l => l.Pattern == PatternId && l.Moment == IsMoment);

    protected override string Describe(IObjectLoad load)
    {
        var x = (FrameConcentratedLoad)load;
        return $"{Show(x.Value)} at {x.Position:0.###}, {x.Direction}";
    }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var mode = Mode.Get<LoadEditMode>();
        var direction = Direction.Get<LoadDirection>();
        ImmutableArray<ObjectId> all = [.. Targets.Select(t => t.Id)];
        if (Deleting) return [new AssignFrameConcentratedLoad(all, PatternId, mode, Moment: IsMoment)];
        var rows = Rows.Where(r => r.IsUsed).ToArray();
        IModelCommand Make(ImmutableArray<ObjectId> ids, LoadRow row, LoadEditMode action, double length) =>
            new AssignFrameConcentratedLoad(ids, PatternId, action, direction, row.Value.Value!.Value, Math.Min(1, row.Distance.Value!.Value / length), IsMoment);
        return IsAbsolute ? [.. Lengths().SelectMany(f => Sequence(rows, mode, (row, action) => Make([f.Key], row, action, f.Value)))]
            : Sequence(rows, mode, (row, action) => Make(all, row, action, 1));
    }
}
