using Structural.Core.Diagnostics;
using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Direction, force or moment, and distances along frames. Absolute distances are converted for each frame.</summary>
internal abstract class FrameLoadViewModelBase : LoadAssignmentViewModelBase<FrameObject>
{
    private readonly Dimension force;
    private readonly Dimension moment;

    protected FrameLoadViewModelBase(FormContext context, Dimension force, Dimension moment) : base(context, "frames")
    {
        this.force = force;
        this.moment = moment;
        Direction = Add(new ChoiceField("Direction", DefinitionOptions.Directions, LoadDirection.Gravity));
        Kind = Add(new ChoiceField("Load type", [new("Force", false), new("Moment", true)], false));
        Distances = Add(new ChoiceField("Distance from end I", [new("Relative, 0 to 1", false), new("Absolute", true)], false));
        MakeRows();
    }

    public ChoiceField Direction { get; }
    public ChoiceField Kind { get; }
    public ChoiceField Distances { get; }
    public LoadRow[] Rows { get; private set; } = [];
    protected bool IsMoment => Kind.Get<bool>();
    protected bool IsAbsolute => Distances.Get<bool>();
    protected Dimension Size => IsMoment ? moment : force;
    private (bool, bool) layout;

    protected override IEnumerable<DraftField> Magnitudes => Rows.SelectMany(r => new DraftField[] { r.Distance, r.Value }).Concat([Direction, Distances]);

    // A new load type or distance type starts an empty table, because the typed numbers would change meaning.
    protected override void FieldEdited()
    {
        if (layout != (IsMoment, IsAbsolute)) MakeRows();
        base.FieldEdited();
    }

    protected virtual void MakeRows()
    {
        foreach (var row in Rows)
        {
            Remove(row.Distance);
            Remove(row.Value);
        }
        layout = (IsMoment, IsAbsolute);
        Rows = [.. Enumerable.Range(1, 4).Select(i => new LoadRow(
            Add(new NumericField($"Distance {i}", IsAbsolute ? Dimension.Distance : Dimension.None, Context.Units,
                IsAbsolute ? NumericField.Nonnegative : NumericField.Fraction, true)),
            Add(new NumericField($"Load {i}", Size, Context.Units, optional: true))))];
        OnPropertyChanged(nameof(Rows));
    }

    protected Dictionary<ObjectId, double> Lengths()
    {
        var points = Context.Model.Points.ToDictionary(p => p.Id);
        return Targets.ToDictionary(f => f.Id, f => f.Length(points));
    }

    protected string? RowError()
    {
        if (Rows.Any(r => r.IsHalf)) return "Give each row a distance and a load, or leave both blank.";
        if (!IsAbsolute || Targets.IsEmpty) return null;
        double shortest = Lengths().Values.Min();
        return Rows.Any(r => r.IsUsed && r.Distance.Value > shortest * (1 + 1e-12))
            ? $"A distance is longer than the shortest selected frame, {Context.Units.Format(shortest, Dimension.Distance)} {Context.Units.Symbol(Dimension.Distance)}." : null;
    }

    protected string Show(double value) => $"{Context.Units.Format(value, Size)} {Context.Units.Symbol(Size)}";
}
