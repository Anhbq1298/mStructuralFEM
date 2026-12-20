using Structural.Application.Commands;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Input;

namespace Structural.Hosts.Desktop;

internal sealed class FrameReleasesViewModel : AssignmentViewModelBase<FrameObject>
{
    private static readonly (string Name, Dimension Spring)[] Components =
    [
        ("Axial  P", Dimension.LineLoad), ("Shear  V2", Dimension.LineLoad), ("Shear  V3", Dimension.LineLoad),
        ("Torsion  T", Dimension.Moment), ("Moment  M2", Dimension.Moment), ("Moment  M3", Dimension.Moment)
    ];

    public FrameReleasesViewModel(FormContext context) : base(context, "frames")
    {
        Rows = [.. Components.Select(c => new ReleaseRow(c.Name, Add(new FlagField(c.Name + " at I")), Spring(c.Name + " spring at I", c.Spring),
            Add(new FlagField(c.Name + " at J")), Spring(c.Name + " spring at J", c.Spring)))];
        ClearCommand = new RelayCommand(() => Set(_ => false, _ => false));
        PinnedCommand = new RelayCommand(() => Set(i => i >= 4, i => i >= 4));
        MomentsICommand = new RelayCommand(() => Set(i => i >= 4, null));
        MomentsJCommand = new RelayCommand(() => Set(null, i => i >= 4));
        Refresh();
    }

    public ReleaseRow[] Rows { get; }
    public IRelayCommand ClearCommand { get; }
    public IRelayCommand PinnedCommand { get; }
    public IRelayCommand MomentsICommand { get; }
    public IRelayCommand MomentsJCommand { get; }
    public override string Help => "A checked component is released at that end. Spring 0 releases it fully, and a positive spring keeps part of the stiffness. " +
        "Moment springs are per radian. Combinations that leave the frame loose are rejected.";

    private NumericField Spring(string label, Dimension dimension) =>
        Add(new NumericField(label, dimension, Context.Units, NumericField.Nonnegative, true));

    // Moments are the last two rows. The quick buttons leave the other rows of an end alone only when it is null.
    private void Set(Func<int, bool>? endI, Func<int, bool>? endJ)
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            if (endI != null) Rows[i].I.IsChecked = endI(i);
            if (endJ != null) Rows[i].J.IsChecked = endJ(i);
        }
    }

    protected override void FieldEdited() => EnableSprings();

    private void EnableSprings()
    {
        foreach (var row in Rows)
        {
            row.SpringI.IsEnabled = row.I.IsChecked == true;
            row.SpringJ.IsEnabled = row.J.IsChecked == true;
        }
    }

    protected override void LoadFields()
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            int index = i;
            double? I(FrameObject f) => FrameSettings.Of(f).Releases.I.Components()[index];
            double? J(FrameObject f) => FrameSettings.Of(f).Releases.J.Components()[index];
            Load(Rows[i].I, f => I(f) != null);
            Load(Rows[i].SpringI, f => I(f));
            Load(Rows[i].J, f => J(f) != null);
            Load(Rows[i].SpringJ, f => J(f));
        }
        EnableSprings();
    }

    private static double? Value(FlagField flag, NumericField spring, double? own) =>
        !flag.For(own != null) ? null : (spring.IsEdited ? spring.Value : own) ?? 0;

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = FrameSettings.Of(target);
        EndFixity End(EndFixity end, Func<ReleaseRow, (FlagField, NumericField)> side)
        {
            var old = end.Components();
            var v = Rows.Select((row, i) => Value(side(row).Item1, side(row).Item2, old[i])).ToArray();
            return new(v[0], v[1], v[2], v[3], v[4], v[5]);
        }
        var releases = new EndReleases(End(own.Releases.I, r => (r.I, r.SpringI)), End(own.Releases.J, r => (r.J, r.SpringJ)));
        return releases == own.Releases ? [] : [new AssignFrameSettings(target.Id, own with { Releases = releases })];
    }
}
