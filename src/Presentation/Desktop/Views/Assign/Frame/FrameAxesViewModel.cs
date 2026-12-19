using Structural.Application.Commands;
using Structural.Core.Domain;
using CommunityToolkit.Mvvm.Input;

namespace Structural.Hosts.Desktop;

internal sealed class FrameAxesViewModel : AssignmentViewModelBase<FrameObject>
{
    public FrameAxesViewModel(FormContext context) : base(context, "frames")
    {
        Angle = Add(new NumericField("Rotation about axis 1", Dimension.Rotation, context.Units));
        PlusCommand = Turn(Math.PI / 2);
        MinusCommand = Turn(-Math.PI / 2);
        DefaultCommand = new RelayCommand(() => Angle.Text = "0");
        Refresh();
    }

    public NumericField Angle { get; }
    public IRelayCommand PlusCommand { get; }
    public IRelayCommand MinusCommand { get; }
    public IRelayCommand DefaultCommand { get; }
    public override string Help => "Turns local axes 2 and 3 about axis 1, which runs from end I to end J. The angle is measured from the default axes.";

    private RelayCommand Turn(double by) => new(() =>
        Angle.Text = Context.Units.Format(Math.IEEERemainder((Angle.Value ?? 0) + by, 2 * Math.PI), Dimension.Rotation), () => !Angle.IsMixed);

    protected override void LoadFields()
    {
        Load(Angle, f => f.Factors?.Angle ?? 0);
        PlusCommand.NotifyCanExecuteChanged();
        MinusCommand.NotifyCanExecuteChanged();
    }

    protected override IEnumerable<IModelCommand> For(FrameObject target)
    {
        var own = target.Factors ?? new();
        double angle = Angle.For(own.Angle) ?? own.Angle;
        return angle == own.Angle ? [] : [new AssignModifiers(target.Id, own with { Angle = angle })];
    }
}
