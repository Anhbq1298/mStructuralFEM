using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class JointMassViewModel : AssignmentViewModelBase<PointObject>
{
    public JointMassViewModel(FormContext context) : base(context, "joints")
    {
        Translations = [.. new[] { "Along X", "Along Y", "Along Z" }.Select(n => Add(new NumericField(n, Dimension.None, context.Units, NumericField.Nonnegative)))];
        Rotations = [.. new[] { "About X", "About Y", "About Z" }.Select(n => Add(new NumericField(n, Dimension.None, context.Units, NumericField.Nonnegative)))];
        Refresh();
    }

    public NumericField[] Translations { get; }
    public NumericField[] Rotations { get; }
    public override string Help => "Mass added to the joint for dynamics, always in kg and kg m². It is not a weight and makes no gravity load.";

    private IEnumerable<NumericField> All => Translations.Concat(Rotations);

    protected override void LoadFields()
    {
        foreach (var (field, i) in All.Select((f, i) => (f, i))) Load(field, p => (double?)(p.Mass ?? new()).Components()[i]);
    }

    protected override IEnumerable<IModelCommand> For(PointObject target)
    {
        var own = target.Mass ?? new();
        double[] m = [.. All.Zip(own.Components(), (f, v) => f.For(v) ?? 0)];
        var next = new PointMass(m[0], m[1], m[2], m[3], m[4], m[5]);
        return next == own ? [] : [new AssignPointMass(target.Id, next == new PointMass() ? null : next)];
    }
}
