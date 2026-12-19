using Structural.Core.Diagnostics;
using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class FrameDistributedLoadViewModel : FrameLoadViewModelBase
{
    public FrameDistributedLoadViewModel(FormContext context) : base(context, Dimension.LineLoad, Dimension.Load)
    {
        Refresh();
    }

    public NumericField Uniform { get; private set; } = null!;
    public override string Help => "The uniform load covers the whole frame. The table adds straight-line loads between its rows, in order from end I. " +
        "Both parts act together. Gravity is positive downward and global Z is positive upward. " +
        "Replace and Delete act on distributed loads of this type in this pattern. Concentrated loads stay.";
    protected override IEnumerable<DraftField> Magnitudes => base.Magnitudes.Append(Uniform);

    protected override string? MagnitudeError
    {
        get
        {
            if (RowError() is { } error) return error;
            var at = Rows.Where(r => r.IsUsed).Select(r => r.Distance.Value!.Value).ToArray();
            if (at.Length == 1) return "The table needs at least two rows.";
            if (at.Zip(at.Skip(1)).Any(x => x.Second <= x.First)) return "Put the distances in increasing order.";
            return at.Length == 0 && Uniform.Value is null or 0 ? "Enter a load." : null;
        }
    }

    protected override void MakeRows()
    {
        if (Uniform != null) Remove(Uniform);
        base.MakeRows();
        Uniform = Add(new NumericField("Uniform load", Size, Context.Units, optional: true));
        OnPropertyChanged(nameof(Uniform));
    }

    protected override IEnumerable<IObjectLoad> Matching(LoadAssignments loads) =>
        loads.FrameDistributed.Where(l => l.Pattern == PatternId && l.Moment == IsMoment);

    protected override string Describe(IObjectLoad load)
    {
        var x = (FrameDistributedLoad)load;
        string size = x.Start == x.End ? Show(x.Start) : $"{Show(x.Start)} to {Show(x.End)}";
        return size + (x is { From: 0, To: 1 } ? "" : $" from {x.From:0.###} to {x.To:0.###}") + $", {x.Direction}";
    }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var mode = Mode.Get<LoadEditMode>();
        var direction = Direction.Get<LoadDirection>();
        ImmutableArray<ObjectId> all = [.. Targets.Select(t => t.Id)];
        if (Deleting) return [new AssignFrameDistributedLoad(all, PatternId, mode, Moment: IsMoment)];
        (double Start, double End, double From, double To)[] Parts(double length)
        {
            var rows = Rows.Where(r => r.IsUsed).Select(r => (At: Math.Min(1, r.Distance.Value!.Value / length), Load: r.Value.Value!.Value)).ToArray();
            var parts = rows.Zip(rows.Skip(1)).Select(x => (x.First.Load, x.Second.Load, x.First.At, x.Second.At));
            return Uniform.Value is { } w and not 0 ? [(w, w, 0, 1), .. parts] : [.. parts];
        }
        ImmutableArray<IModelCommand> Make(ImmutableArray<ObjectId> ids, double length) => Sequence(Parts(length), mode,
            (p, action) => new AssignFrameDistributedLoad(ids, PatternId, action, direction, p.Start, p.End, p.From, p.To, IsMoment));
        return IsAbsolute ? [.. Lengths().SelectMany(f => Make([f.Key], f.Value))] : Make(all, 1);
    }
}
