using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Structural.Application.Queries;

namespace Structural.Hosts.Desktop;

internal sealed class SelectObjectsViewModel : DialogViewModelBase
{
    public SelectObjectsViewModel(FormContext context) : base(context)
    {
        Story = Add(new ChoiceField("Story", [new Option("Any", ChoiceField.None), .. context.Model.Definitions.Stories.Select(s => new Option(context.Model.Definitions.NameOf(s.Id), s.Id))], ChoiceField.None));
        Section = Add(new ChoiceField("Section", [new Option("Any", ChoiceField.None), .. DefinitionOptions.Names(context.Model, DefinitionKind.FrameSection, context.Model.Definitions.FrameSections.Select(s => s.Id.Value)),
            .. DefinitionOptions.Names(context.Model, DefinitionKind.ShellSection, context.Model.Definitions.ShellSections.Select(s => s.Id.Value))], ChoiceField.None));
        Group = Add(new ChoiceField("Group", [new Option("Any", ChoiceField.None), .. DefinitionOptions.Names(context.Model, DefinitionKind.Group, context.Model.Objects().SelectMany(o => o.Groups))], ChoiceField.None));
        Kind = Add(new ChoiceField("Objects", [new("All", 0), new("Joints", 1), new("Frames", 2), new("Shells", 3)], 0));
        Extend = Add(new FlagField("Add to the current selection"));
    }

    public ChoiceField Story { get; }
    public ChoiceField Section { get; }
    public ChoiceField Group { get; }
    public ChoiceField Kind { get; }
    public FlagField Extend { get; }
    public override string Help => "Selects the objects that match every condition. Nothing in the model changes.";
    private string outcome = "";
    // Selection is allowed while the model is locked.
    public override string? Blocked => null;
    protected override string Unchanged => outcome;

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var model = Context.Model;
        IEnumerable<IStructuralObject> objects = Kind.Get<int>() switch
        {
            1 => model.Points,
            2 => model.Frames,
            3 => model.Areas,
            _ => model.Objects()
        };
        var kinds = objects.Select(o => o.Id).ToHashSet();
        var found = new ObjectFilter(Story.Value as StoryId?, Group.Name, Section.Name).Find(model).Where(kinds.Contains).ToArray();
        if (Extend.IsChecked == true) Context.Selection.Add(found);
        else Context.Selection.Set(found);
        outcome = $"{found.Length} objects match. {Context.Selection.Ids.Length} are selected.";
        return [];
    }
}
