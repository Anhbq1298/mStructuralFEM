using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class PointDisplacementViewModel : LoadAssignmentViewModelBase<PointObject>
{
    public PointDisplacementViewModel(FormContext context) : base(context, "joints")
    {
        Translations = [.. new[] { "Along X", "Along Y", "Along Z  (+ up)" }.Select(n => Add(new NumericField(n, Dimension.Distance, context.Units, initial: 0)))];
        Rotations = [.. new[] { "About X", "About Y", "About Z" }.Select(n => Add(new NumericField(n, Dimension.Rotation, context.Units, initial: 0)))];
        Refresh();
    }

    public NumericField[] Translations { get; }
    public NumericField[] Rotations { get; }
    public override string Help => "A movement forced on a support, such as settlement, in global axes. It acts only in directions that are restrained. " +
        "Replace and Delete act on joint displacements in this pattern only. Joint forces stay.";

    protected override IEnumerable<DraftField> Magnitudes => Translations.Concat(Rotations);
    protected override string? MagnitudeError => Translations.Concat(Rotations).All(f => f.Value is null or 0) ? "Enter a movement."
        : Mode.Get<LoadEditMode>() != LoadEditMode.Delete && Targets.FirstOrDefault(Loose) is { } free
            ? $"Joint {free.Label} is free in a direction with a movement. Restrain it first." : null;

    private bool Loose(PointObject point) => Translations.Concat(Rotations).Where((f, i) => f.Value is not (null or 0) && !point.Restraints.HasFlag((Restraint)(1 << i))).Any();

    protected override IEnumerable<IObjectLoad> Matching(LoadAssignments loads) => loads.PointDisplacements.Where(l => l.Pattern == PatternId);

    protected override string Describe(IObjectLoad load)
    {
        var x = (PointDisplacement)load;
        string All(V3 v, Dimension d) => $"({Context.Units.Format(v.X, d)}, {Context.Units.Format(v.Y, d)}, {Context.Units.Format(v.Z, d)}) {Context.Units.Symbol(d)}";
        return "U " + All(x.Translation, Dimension.Distance) + (x.Rotation == default ? "" : ", R " + All(x.Rotation, Dimension.Rotation));
    }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        static V3 Vector(NumericField[] f) => new(f[0].Value ?? 0, f[1].Value ?? 0, f[2].Value ?? 0);
        return [new AssignPointDisplacement([.. Targets.Select(t => t.Id)], PatternId, Mode.Get<LoadEditMode>(), Vector(Translations), Vector(Rotations))];
    }
}
