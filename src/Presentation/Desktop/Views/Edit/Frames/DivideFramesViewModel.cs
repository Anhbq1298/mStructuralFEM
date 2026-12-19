using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class DivideFramesViewModel : GeometryViewModelBase<FrameObject>
{
    public DivideFramesViewModel(FormContext context) : base(context, "frames")
    {
        Way = Add(new ChoiceField("Divide", [new("Into equal parts", 0), new("At joints on the frame", 1), new("At joints and crossing frames", 2)], 0));
        Parts = Add(new NumericField("Number of parts", Dimension.None, context.Units, Whole, initial: 2));
        Refresh();
    }

    public ChoiceField Way { get; }
    public NumericField Parts { get; }
    public override string Help => "Splits each selected frame. Loads and assignments move to the new pieces, so the total load stays the same.";

    protected override void FieldEdited() => Parts.IsEnabled = Way.Get<int>() == 0;

    protected override IEnumerable<IModelCommand> Edits()
    {
        int way = Way.Get<int>();
        return Targets.Select(t => (IModelCommand)(way == 0 ? new DivideFrame(t.Id, (int)Parts.Value!.Value) : new DivideFrameAtJoints(t.Id, way == 2)));
    }
}
