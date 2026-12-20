using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class MoveJointsViewModel : GeometryViewModelBase<PointObject>
{
    public MoveJointsViewModel(FormContext context) : base(context, "joints")
    {
        Distances = [.. new[] { "Along X", "Along Y", "Along Z" }.Select(n => Add(new NumericField(n, Dimension.Distance, context.Units, initial: 0)))];
        Refresh();
    }

    public NumericField[] Distances { get; }
    public override string Help => "Moves the selected joints, and everything connected to them, by one global distance. " +
        "Floors must stay horizontal and walls vertical. A joint cannot land on another joint. Use Merge Joints for that.";
    public override string? Blocked => base.Blocked ?? (Distances.All(d => d.Value is null or 0) ? "Enter a distance." : null);

    protected override IEnumerable<IModelCommand> Edits() =>
        [new MovePoints([.. Targets.Select(t => t.Id)], new(Distances[0].Value!.Value, Distances[1].Value!.Value, Distances[2].Value!.Value))];
}
