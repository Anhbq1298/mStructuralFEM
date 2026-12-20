using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ReplicateRadialViewModel : GeometryViewModelBase<IStructuralObject>
{
    public ReplicateRadialViewModel(FormContext context) : base(context, "objects")
    {
        X = Add(new NumericField("Centre X", Dimension.Distance, context.Units, initial: 0));
        Y = Add(new NumericField("Centre Y", Dimension.Distance, context.Units, initial: 0));
        Angle = Add(new NumericField("Angle step, deg", Dimension.None, context.Units, initial: 90));
        Count = Add(new NumericField("Number of copies", Dimension.None, context.Units, Whole, initial: 3));
        Rise = Add(new NumericField("Rise per copy", Dimension.Distance, context.Units, initial: 0));
        WithAssignments = Add(new FlagField("Copy assignments and loads", true));
        Refresh();
    }

    public NumericField X { get; }
    public NumericField Y { get; }
    public NumericField Angle { get; }
    public NumericField Count { get; }
    public NumericField Rise { get; }
    public FlagField WithAssignments { get; }
    public override string Help => "Turns copies about a vertical axis, counter-clockwise for a positive angle. A copy that would land on an object of the same type is left out.";

    protected override string Done => command!.Skipped(Before, Context.Model) is var skipped and > 0
        ? $"{base.Done} {skipped} copies were left out because an object was already there." : base.Done;

    private ReplicateCommand? command;

    protected override IEnumerable<IModelCommand> Edits() => [command = new ReplicateRadial(Chosen, new(X.Value!.Value, Y.Value!.Value, 0), Angle.Value!.Value, (int)Count.Value!.Value, Rise.Value!.Value, WithAssignments.IsChecked == true)];
}
