using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ReplicateStoriesViewModel : GeometryViewModelBase<IStructuralObject>
{
    public ReplicateStoriesViewModel(FormContext context) : base(context, "objects")
    {
        WithAssignments = Add(new FlagField("Copy assignments and loads", true));
        Stories = [.. context.Model.Definitions.Stories.OrderByDescending(s => s.Elevation).Select(s => Add(new FlagField(s.Id.Value)))];
        Refresh();
    }

    public FlagField WithAssignments { get; }
    public override string Help => "Copies the selected objects to the ticked stories at the same plan position. A copy that would land on an object of the same type is left out.";
    public FlagField[] Stories { get; }
    public override string? Blocked => base.Blocked ?? (Stories.All(s => s.IsChecked != true) ? "Tick at least one story." : null);

    protected override string Done => command!.Skipped(Before, Context.Model) is var skipped and > 0
        ? $"{base.Done} {skipped} copies were left out because an object was already there." : base.Done;

    private ReplicateCommand? command;

    protected override IEnumerable<IModelCommand> Edits() => [command = new ReplicateToStories(Chosen, [.. Stories.Where(s => s.IsChecked == true).Select(s => new StoryId(s.Label))], WithAssignments.IsChecked == true)];
}
