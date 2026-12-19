using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ExtrudeFramesViewModel : GeometryViewModelBase<FrameObject>
{
    public ExtrudeFramesViewModel(FormContext context) : base(context, "frames")
    {
        DX = Add(new NumericField("Along X", Dimension.Distance, context.Units, initial: 0));
        DY = Add(new NumericField("Along Y", Dimension.Distance, context.Units, initial: 0));
        DZ = Add(new NumericField("Along Z", Dimension.Distance, context.Units, initial: 3));
        Section = Add(new ChoiceField("Shell section", [.. DefinitionOptions.ShellSections(context.Model, true), .. DefinitionOptions.ShellSections(context.Model, false)], context.Model.Definitions.ShellSections.FirstOrDefault()?.Id));
        Refresh();
    }

    public NumericField DX { get; }
    public NumericField DY { get; }
    public NumericField DZ { get; }
    public ChoiceField Section { get; }
    public override string Help => "Sweeps each selected frame into a shell. Use a wall section for a vertical sweep and a slab section for a horizontal one.";

    protected override IEnumerable<IModelCommand> Edits() => [new ExtrudeFrames(Chosen, new(DX.Value!.Value, DY.Value!.Value, DZ.Value!.Value), Section.Get<ShellSectionId>())];
}
