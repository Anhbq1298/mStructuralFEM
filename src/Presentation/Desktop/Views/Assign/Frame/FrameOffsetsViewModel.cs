using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class FrameOffsetsViewModel : AssignmentViewModelBase<FrameObject>
{
    public FrameOffsetsViewModel(FormContext context) : base(context, "frames")
    {
        I = Add(new NumericField("Length at end I", Dimension.Distance, context.Units, NumericField.Nonnegative));
        J = Add(new NumericField("Length at end J", Dimension.Distance, context.Units, NumericField.Nonnegative));
        Rigid = Add(new NumericField("Rigid zone factor", Dimension.None, context.Units, NumericField.Fraction));
        Refresh();
    }

    public NumericField I { get; }
    public NumericField J { get; }
    public NumericField Rigid { get; }
    public override string Help => "Lengths from each joint to the face of the support. The factor says how much of each length is rigid, from 0 to 1. " +
        "The clear span must stay above zero. Offsets taken from connected members are not available yet.";

    protected override void LoadFields()
    {
        Load(I, f => FrameSettings.Of(f).Offsets.I);
        Load(J, f => FrameSettings.Of(f).Offsets.J);
        Load(Rigid, f => FrameSettings.Of(f).Offsets.RigidZoneFactor);
    }

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = FrameSettings.Of(target);
        var offsets = own.Offsets with
        {
            I = I.For(own.Offsets.I) ?? own.Offsets.I,
            J = J.For(own.Offsets.J) ?? own.Offsets.J,
            RigidZoneFactor = Rigid.For(own.Offsets.RigidZoneFactor) ?? own.Offsets.RigidZoneFactor
        };
        return offsets == own.Offsets ? [] : [new AssignFrameSettings(target.Id, own with { Offsets = offsets })];
    }
}
