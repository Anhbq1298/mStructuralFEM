using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class DrawOnGridViewModel : DialogViewModelBase
{
    public DrawOnGridViewModel(FormContext context) : base(context)
    {
        Kind = Add(new ChoiceField("Draw", EnumOptions.Of<GridDrawing>(), GridDrawing.Columns));
        Grid = Add(new ChoiceField("Grid system", [.. Grids(context.Model).Select(g => new Option(context.Model.Definitions.NameOf(DefinitionKind.GridSystem, g.Name), g.Name))], Grids(context.Model).FirstOrDefault()?.Name));
        Story = Add(new ChoiceField("Story", [.. context.Model.Definitions.Stories.OrderBy(s => s.Elevation).Skip(1).Select(s => new Option(context.Model.Definitions.NameOf(s.Id), s.Id))], context.Model.Definitions.Stories.OrderBy(s => s.Elevation).Skip(1).FirstOrDefault()?.Id));
        Section = Add(new ChoiceField("Section", []));
        ShowSections();
    }

    public ChoiceField Kind { get; }
    public ChoiceField Grid { get; }
    public ChoiceField Story { get; }
    public ChoiceField Section { get; }
    public override string Help => "Draws columns at grid points, beams along grid lines or floors in grid bays of one story. Places that already hold such an object are left alone.";
    public override string? Blocked => base.Blocked ?? (Grid.Name == null ? "Define a grid system first." : Section.Name == null ? "Choose a section." : null);
    protected override string Done => "Drawn.";

    private static IEnumerable<GridSystem> Grids(PhysicalModel model) => model.Definitions.Grids.IsDefault ? [] : model.Definitions.Grids;

    protected override void FieldEdited() => ShowSections();

    private void ShowSections()
    {
        var d = Context.Model.Definitions;
        Section.Options = [.. Kind.Get<GridDrawing>() is GridDrawing.Columns or GridDrawing.Beams
            ? DefinitionOptions.Names(Context.Model, DefinitionKind.FrameSection, d.FrameSections.Select(s => s.Id.Value))
            : DefinitionOptions.Names(Context.Model, DefinitionKind.ShellSection, d.ShellSections.Where(s => s is not WallSection).Select(s => s.Id.Value))];
    }

    protected override ImmutableArray<IModelCommand> Commands() => [new DrawOnGrid(Grid.Name!, Story.Get<StoryId>(), Kind.Get<GridDrawing>(), Section.Name!)];
}
