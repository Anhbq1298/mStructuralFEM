using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ReplicateLinearViewModel : GeometryViewModelBase<IStructuralObject>
{
    public ReplicateLinearViewModel(FormContext context) : base(context, "objects")
    {
        DX = Add(new NumericField("Step X", Dimension.Distance, context.Units, initial: 0));
        DY = Add(new NumericField("Step Y", Dimension.Distance, context.Units, initial: 0));
        DZ = Add(new NumericField("Step Z", Dimension.Distance, context.Units, initial: 0));
        Count = Add(new NumericField("Number of copies", Dimension.None, context.Units, Whole, initial: 1));
        WithAssignments = Add(new FlagField("Copy assignments and loads", true));
        Refresh();
    }

    public NumericField DX { get; }
    public NumericField DY { get; }
    public NumericField DZ { get; }
    public NumericField Count { get; }
    public FlagField WithAssignments { get; }
    public override string Help => "Copies the selected objects at equal steps. A copy that would land on an object of the same type is left out.";

    protected override string Done => command!.Skipped(Before, Context.Model) is var skipped and > 0
        ? $"{base.Done} {skipped} copies were left out because an object was already there." : base.Done;

    private ReplicateCommand? command;

    protected override IEnumerable<IModelCommand> Edits() => [command = new ReplicateLinear(Chosen, new(DX.Value!.Value, DY.Value!.Value, DZ.Value!.Value), (int)Count.Value!.Value, WithAssignments.IsChecked == true)];
}
