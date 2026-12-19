using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ExtrudeJointsViewModel : GeometryViewModelBase<PointObject>
{
    public ExtrudeJointsViewModel(FormContext context) : base(context, "joints")
    {
        DX = Add(new NumericField("Along X", Dimension.Distance, context.Units, initial: 0));
        DY = Add(new NumericField("Along Y", Dimension.Distance, context.Units, initial: 0));
        DZ = Add(new NumericField("Along Z", Dimension.Distance, context.Units, initial: 3));
        Section = Add(new ChoiceField("Frame section", DefinitionOptions.FrameSections(context.Model), context.Model.Definitions.FrameSections.FirstOrDefault()?.Id));
        Refresh();
    }

    public NumericField DX { get; }
    public NumericField DY { get; }
    public NumericField DZ { get; }
    public ChoiceField Section { get; }
    public override string Help => "Draws a frame from each selected joint to a new joint at the given distance.";

    protected override IEnumerable<IModelCommand> Edits() => [new ExtrudePoints(Chosen, new(DX.Value!.Value, DY.Value!.Value, DZ.Value!.Value), Section.Get<FrameSectionId>())];
}
