using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class JointSpringsViewModel : AssignmentViewModelBase<PointObject>
{
    public JointSpringsViewModel(FormContext context) : base(context, "joints")
    {
        Translations = [.. new[] { "Along X", "Along Y", "Along Z" }.Select(n => Add(new NumericField(n, new(1, -1), context.Units, NumericField.Nonnegative)))];
        Rotations = [.. new[] { "About X", "About Y", "About Z" }.Select(n => Add(new NumericField(n, Dimension.Moment, context.Units, NumericField.Nonnegative)))];
        Refresh();
    }

    public NumericField[] Translations { get; }
    public NumericField[] Rotations { get; }
    public override string Help => "Linear springs to the ground in global directions. Rotational stiffness is per radian. " +
        "Zero means no spring. The springs do not couple with each other.";

    private IEnumerable<NumericField> All => Translations.Concat(Rotations);

    protected override void LoadFields()
    {
        foreach (var (field, i) in All.Select((f, i) => (f, i))) Load(field, p => (double?)(p.Springs ?? new()).Components()[i]);
    }

    protected override IEnumerable<IModelCommand> For(PointObject target)
    {
        var own = target.Springs ?? new();
        double[] k = [.. All.Zip(own.Components(), (f, v) => f.For(v) ?? 0)];
        var next = new PointSprings(k[0], k[1], k[2], k[3], k[4], k[5]);
        return next == own ? [] : [new AssignPointSprings(target.Id, next == new PointSprings() ? null : next)];
    }
}
