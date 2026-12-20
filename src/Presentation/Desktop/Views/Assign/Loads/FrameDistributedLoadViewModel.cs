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

    protected override string? MagnitudeError => RowError() ?? AssignFrameLoadProfile.Problem(Uniform.Value ?? 0, Ordinates);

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

    protected override ImmutableArray<IModelCommand> Commands() => [new AssignFrameLoadProfile(TargetIds, PatternId, Mode.Get<LoadEditMode>(),
        Direction.Get<LoadDirection>(), Deleting ? 0 : Uniform.Value ?? 0, Deleting ? [] : Ordinates, IsAbsolute, IsMoment)];
}
