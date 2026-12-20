using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class DivideShellsViewModel : GeometryViewModelBase<AreaObject>
{
    public DivideShellsViewModel(FormContext context) : base(context, "shells")
    {
        Along = Add(new NumericField("Parts along edge 1", Dimension.None, context.Units, Whole, initial: 2));
        Across = Add(new NumericField("Parts along edge 2", Dimension.None, context.Units, Whole, initial: 2));
        Refresh();
    }

    public NumericField Along { get; }
    public NumericField Across { get; }
    public override string Help => "Splits each selected four-sided shell into a grid. Edge 1 runs from the first corner to the second. Area loads stay on the pieces.";

    protected override IEnumerable<IModelCommand> Edits() => Targets.Select(t => new DivideArea(t.Id, (int)Along.Value!.Value, (int)Across.Value!.Value));
}
