using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class MergeShellsViewModel : GeometryViewModelBase<AreaObject>
{
    public MergeShellsViewModel(FormContext context) : base(context, "shells")
    {
        Refresh();
    }

    public override string Help => "Merges two shells that share an edge into one. They need the same section and assignments, and the result must be convex.";
    public override string? Blocked => base.Blocked ?? (Targets.Length != 2 ? "Select exactly two shells." : null);

    protected override IEnumerable<IModelCommand> Edits() => [new MergeAreas(Chosen[0], Chosen[1])];
}
