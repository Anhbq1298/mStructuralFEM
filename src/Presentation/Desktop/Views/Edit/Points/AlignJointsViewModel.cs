using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class AlignJointsViewModel : GeometryViewModelBase<PointObject>
{
    public AlignJointsViewModel(FormContext context) : base(context, "joints")
    {
        Target = Add(new ChoiceField("Align to", [new("X coordinate", 0), new("Y coordinate", 1), new("Line through the first and last selected joint", 2)], 0));
        Value = Add(new NumericField("Coordinate", Dimension.Distance, context.Units, initial: 0));
        Refresh();
    }

    public ChoiceField Target { get; }
    public NumericField Value { get; }
    public override string Help => "Moves the selected joints in plan. Elevations stay. A line needs at least three joints, and its two ends do not move.";
    public override string? Blocked => base.Blocked ?? (Target.Get<int>() == 2 && Targets.Length < 3 ? "Select at least three joints for a line." : null);

    protected override void FieldEdited() => Value.IsEnabled = Target.Get<int>() < 2;

    protected override IEnumerable<IModelCommand> Edits()
    {
        int way = Target.Get<int>();
        if (way < 2) return [new AlignPointsToCoordinate(Chosen, way == 0 ? GridAxis.X : GridAxis.Y, Value.Value!.Value)];
        var at = Targets.ToDictionary(p => p.Id, p => p.Position);
        return [new AlignPoints(Chosen, at[Chosen[0]], at[Chosen[^1]])];
    }
}
