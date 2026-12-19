using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ReplicateMirrorViewModel : GeometryViewModelBase<IStructuralObject>
{
    public ReplicateMirrorViewModel(FormContext context) : base(context, "objects")
    {
        X1 = Add(new NumericField("Line point 1, X", Dimension.Distance, context.Units, initial: 0));
        Y1 = Add(new NumericField("Line point 1, Y", Dimension.Distance, context.Units, initial: 0));
        X2 = Add(new NumericField("Line point 2, X", Dimension.Distance, context.Units, initial: 0));
        Y2 = Add(new NumericField("Line point 2, Y", Dimension.Distance, context.Units, initial: 1));
        WithAssignments = Add(new FlagField("Copy assignments and loads", true));
        Refresh();
    }

    public NumericField X1 { get; }
    public NumericField Y1 { get; }
    public NumericField X2 { get; }
    public NumericField Y2 { get; }
    public FlagField WithAssignments { get; }
    public override string Help => "Mirrors the selected objects about a vertical plane through two plan points. Loads are mirrored too.";

    protected override string Done => command!.Skipped(Before, Context.Model) is var skipped and > 0
        ? $"{base.Done} {skipped} copies were left out because an object was already there." : base.Done;

    private ReplicateCommand? command;

    protected override IEnumerable<IModelCommand> Edits() => [command = new ReplicateMirror(Chosen, new(X1.Value!.Value, Y1.Value!.Value, 0), new(X2.Value!.Value, Y2.Value!.Value, 0), WithAssignments.IsChecked == true)];
}
