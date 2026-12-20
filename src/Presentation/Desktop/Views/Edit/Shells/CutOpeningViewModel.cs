using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class CutOpeningViewModel : GeometryViewModelBase<AreaObject>
{
    public CutOpeningViewModel(FormContext context) : base(context, "floors or walls")
    {
        Start = [Add(new NumericField("Distance along the first edge", Dimension.Distance, context.Units, NumericField.Nonnegative, initial: 1)),
            Add(new NumericField("Distance across", Dimension.Distance, context.Units, NumericField.Nonnegative, initial: 1))];
        Size = [Add(new NumericField("Length along the first edge", Dimension.Distance, context.Units, NumericField.Positive, initial: 1)),
            Add(new NumericField("Width across", Dimension.Distance, context.Units, NumericField.Positive, initial: 1))];
        Refresh();
    }

    public NumericField[] Start { get; }
    public NumericField[] Size { get; }
    public override string Help => "Adds a rectangular opening to each selected floor or wall. Distances start at its first corner. " +
        "An opening has no stiffness, mass or weight. It needs the automatic mesh for analysis.";

    protected override bool Accepts(AreaObject item) => item.Role != AreaRole.Opening;

    protected override IEnumerable<IModelCommand> Edits() => Targets.Select(t =>
        new CutOpening(t.Id, Start[0].Value!.Value, Start[1].Value!.Value, Size[0].Value!.Value, Size[1].Value!.Value));
}
