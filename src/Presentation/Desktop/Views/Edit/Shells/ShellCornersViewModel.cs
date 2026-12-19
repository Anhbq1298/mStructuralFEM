using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ShellCornersViewModel : GeometryViewModelBase<AreaObject>
{
    public ShellCornersViewModel(FormContext context) : base(context, "shells")
    {
        Way = Add(new ChoiceField("Action", [new("Add a corner after", true), new("Remove the corner", false)], true));
        Corner = Add(new NumericField("Corner number", Dimension.None, context.Units, Whole, initial: 1));
        Place = [.. new[] { "X", "Y", "Z" }.Select(n => Add(new NumericField(n, Dimension.Distance, context.Units, initial: 0)))];
        Refresh();
    }

    public ChoiceField Way { get; }
    public NumericField Corner { get; }
    public NumericField[] Place { get; }
    public override string Help => "Corners are numbered from 1 in drawing order. A new corner needs global coordinates in the plane of the shell. " +
        "The outline can become concave but cannot cross itself. Such shells need the automatic mesh for analysis.";
    public override string? Blocked => base.Blocked ?? (Targets.Length != 1 ? "Select one shell." : null);

    protected override void FieldEdited()
    {
        foreach (var field in Place) field.IsEnabled = Way.Get<bool>();
    }

    // Starts at the middle of the edge after the corner, which is the usual place to pull from.
    protected override void LoadFields()
    {
        if (Place == null || Targets.Length != 1 || Place.Any(p => p.IsEdited)) return;
        var points = Context.Model.Points.ToDictionary(p => p.Id, p => p.Position);
        var corners = Targets[0].Corners;
        var middle = (points[corners[0]] + points[corners[1]]) * 0.5;
        for (int i = 0; i < 3; i++) Place[i].Load([(double?)middle[i]], false);
    }

    protected override IEnumerable<IModelCommand> Edits()
    {
        int corner = (int)Corner.Value!.Value - 1;
        return [Way.Get<bool>() ? new AddAreaVertex(Targets[0].Id, corner, new(Place[0].Value!.Value, Place[1].Value!.Value, Place[2].Value!.Value))
            : new RemoveAreaVertex(Targets[0].Id, corner)];
    }
}
