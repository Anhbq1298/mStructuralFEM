using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class AssignGroupViewModel : GeometryViewModelBase<IStructuralObject>
{
    public AssignGroupViewModel(FormContext context) : base(context, "objects")
    {
        Group = Add(new ChoiceField("Group", Names(context.Model), Names(context.Model).FirstOrDefault()?.Value));
        Action = Add(new ChoiceField("Action", [new("Add to the group", true), new("Remove from the group", false)], true));
        Refresh();
    }

    public ChoiceField Group { get; }
    public ChoiceField Action { get; }
    public override string Help => "Adds the selected objects to a group or takes them out. Other groups of the objects stay.";
    public override string? Blocked => base.Blocked ?? (Group.Name == null ? "Define a group first." : null);
    protected override string Done => "Assigned.";

    private static IReadOnlyList<Option> Names(PhysicalModel model) =>
        [.. (model.Definitions.Groups.IsDefault ? [] : model.Definitions.Groups).Select(g => new Option(model.Definitions.NameOf(DefinitionKind.Group, g.Name), g.Name))];

    protected override void LoadFields() => Group.Options = Names(Context.Model);

    protected override IEnumerable<IModelCommand> Edits()
    {
        string name = Group.Name!;
        bool add = Action.Get<bool>();
        return Targets.Where(t => t.Groups.Contains(name) != add).Select(t => new AssignGroups(t.Id, add ? t.Groups.Add(name) : t.Groups.Remove(name)));
    }
}
