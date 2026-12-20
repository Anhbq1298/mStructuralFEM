using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class JointCoordinatesViewModel : AssignmentViewModelBase<PointObject>
{
    public JointCoordinatesViewModel(FormContext context) : base(context, "joints")
    {
        Coordinates = [.. new[] { "X", "Y", "Z" }.Select(n => Add(new NumericField(n, Dimension.Distance, context.Units)))];
        Refresh();
    }

    public NumericField[] Coordinates { get; }
    public override string Help => "Global coordinates. Only the values you change are applied, so several joints can share a new X and keep their own Y. " +
        "A joint that changes elevation moves to the story at or above it.";

    protected override void LoadFields()
    {
        for (int i = 0; i < 3; i++)
        {
            int axis = i;
            Load(Coordinates[i], p => (double?)p.Position[axis]);
        }
    }

    protected override IEnumerable<IModelCommand> For(PointObject target) => [];

    protected override ImmutableArray<IModelCommand> Commands()
    {
        double?[] values = [.. Coordinates.Select(c => c.IsEdited ? c.Value : null)];
        return values.All(v => v == null) ? [] : [new SetCoordinates([.. Targets.Select(t => t.Id)], values[0], values[1], values[2])];
    }
}
