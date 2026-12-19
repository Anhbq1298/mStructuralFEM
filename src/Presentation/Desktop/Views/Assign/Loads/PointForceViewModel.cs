using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class PointForceViewModel : LoadAssignmentViewModelBase<PointObject>
{
    public PointForceViewModel(FormContext context) : base(context, "joints")
    {
        Forces = [.. new[] { "Force X", "Force Y", "Force Z  (+ up)" }.Select(n => Add(new NumericField(n, Dimension.Load, context.Units, initial: 0)))];
        Moments = [.. new[] { "Moment about X", "Moment about Y", "Moment about Z" }.Select(n => Add(new NumericField(n, Dimension.Moment, context.Units, initial: 0)))];
        Refresh();
    }

    public NumericField[] Forces { get; }
    public NumericField[] Moments { get; }
    public override string Help => "Global axes. Positive Z acts upward, and moments follow the right-hand rule. " +
        "Replace and Delete act on joint forces in this pattern only. Joint displacements stay.";
    protected override IEnumerable<DraftField> Magnitudes => Forces.Concat(Moments);
    protected override string? MagnitudeError => Forces.Concat(Moments).All(f => f.Value is null or 0) ? "Enter a force or moment." : null;

    protected override IEnumerable<IObjectLoad> Matching(LoadAssignments loads) => loads.PointForces.Where(l => l.Pattern == PatternId);

    protected override string Describe(IObjectLoad load)
    {
        var x = (PointForce)load;
        string F(double v, Dimension d) => Context.Units.Format(v, d);
        return $"F ({F(x.Force.X, Dimension.Load)}, {F(x.Force.Y, Dimension.Load)}, {F(x.Force.Z, Dimension.Load)}) {Context.Units.Symbol(Dimension.Load)}" +
            (x.Moment == default ? "" : $", M ({F(x.Moment.X, Dimension.Moment)}, {F(x.Moment.Y, Dimension.Moment)}, {F(x.Moment.Z, Dimension.Moment)}) {Context.Units.Symbol(Dimension.Moment)}");
    }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        static V3 Vector(NumericField[] f) => new(f[0].Value ?? 0, f[1].Value ?? 0, f[2].Value ?? 0);
        return [new AssignPointForce([.. Targets.Select(t => t.Id)], PatternId, Mode.Get<LoadEditMode>(), Vector(Forces), Vector(Moments))];
    }
}
