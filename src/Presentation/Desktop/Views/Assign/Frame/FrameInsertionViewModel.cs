using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class FrameInsertionViewModel : AssignmentViewModelBase<FrameObject>
{
    private static readonly string[] Titles = ["Bottom left", "Bottom center", "Bottom right", "Middle left", "Middle center", "Middle right",
        "Top left", "Top center", "Top right", "Centroid", "Shear center"];

    public FrameInsertionViewModel(FormContext context) : base(context, "frames")
    {
        Point = Add(new ChoiceField("Cardinal point", [.. Titles.Select((t, i) => new Option($"{i + 1}  {t}", i + 1))]));
        Refresh();
    }

    public ChoiceField Point { get; }
    public override string Help => "The point of the section that lies on the line between the joints. Other points than the centroid make an eccentric frame. " +
        "General sections have no outline, so they accept only the centroid.";

    protected override void LoadFields() => Load(Point, f => FrameSettings.Of(f).CardinalPoint);

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = FrameSettings.Of(target);
        return !Point.IsEdited || Point.Get<int>() == own.CardinalPoint ? [] : [new AssignFrameSettings(target.Id, own with { CardinalPoint = Point.Get<int>() })];
    }
}
