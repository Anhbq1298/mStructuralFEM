using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class DrawPointViewModel : DrawFormViewModel
{
    private readonly PointFields fields;

    public DrawPointViewModel(FormContext context) : base(context, "Point")
    {
        fields = new(context.Units, default, Restraint.Free);
        foreach (var field in fields.All) Add(field);
        Groups = [new("Object", [Label, Story]), .. fields.Groups];
    }

    protected override ImmutableArray<IModelCommand> Commands() =>
        [new AddPoint(new(NewId, Label.Text.Trim(), Story.Get<StoryId>(), fields.Position, fields.Restraints))];
}
