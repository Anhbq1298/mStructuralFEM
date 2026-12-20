using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class ShellSectionViewModel : AssignmentViewModelBase<AreaObject>
{
    public ShellSectionViewModel(FormContext context) : base(context, "shells")
    {
        Section = Add(new ChoiceField("Section", []));
        Refresh();
    }

    public ChoiceField Section { get; }
    public override string? Blocked => Targets.Any(a => a.IsWall) && Targets.Any(a => !a.IsWall)
        ? "Select only walls or only floors. They use different sections." : base.Blocked;
    public override string Help => "Replaces the section of the selected floors or walls. Labels, diaphragms, modifiers and loads stay.";

    protected override bool Accepts(AreaObject item) => item.Role != AreaRole.Opening;

    protected override void LoadFields()
    {
        Section.Options = DefinitionOptions.ShellSections(Context.Model, Targets.FirstOrDefault()?.IsWall == true);
        Load(Section, a => a.Section);
    }

    protected override IEnumerable<IModelCommand> For(AreaObject target) =>
        !Section.IsEdited || Equals(Section.Value, target.Section) ? [] : [new AssignShellSection(target.Id, Section.Get<ShellSectionId>())];
}
