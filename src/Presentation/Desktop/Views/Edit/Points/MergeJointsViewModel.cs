using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class MergeJointsViewModel : GeometryViewModelBase<PointObject>
{
    public MergeJointsViewModel(FormContext context) : base(context, "joints")
    {
        Tolerance = Add(new NumericField("Merge tolerance", Dimension.Distance, context.Units, NumericField.Positive, initial: 0.01));
        Refresh();
    }

    public NumericField Tolerance { get; }
    public override string Help => "Moves everything at nearby joints onto the joint you selected first. Only joints of the same story within the tolerance are merged.";

    protected override IEnumerable<IModelCommand> Edits() => [new MergePoints(Chosen[0], Tolerance.Value!.Value)];
}
