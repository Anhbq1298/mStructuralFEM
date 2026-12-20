using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class FrameSectionViewModel : AssignmentViewModelBase<FrameObject>
{
    public FrameSectionViewModel(FormContext context) : base(context, "frames")
    {
        Section = Add(new ChoiceField("Section", DefinitionOptions.FrameSections(context.Model)));
        Refresh();
    }

    public ChoiceField Section { get; }
    public override string Help => "Replaces the section of the selected frames. Releases, offsets, modifiers and loads stay.";

    protected override void LoadFields()
    {
        Section.Options = DefinitionOptions.FrameSections(Context.Model);
        Load(Section, f => f.Section);
    }

    protected override IEnumerable<IModelCommand> For(FrameObject target) =>
        !Section.IsEdited || Equals(Section.Value, target.Section) ? [] : [new AssignSection(target.Id, Section.Get<FrameSectionId>())];
}
