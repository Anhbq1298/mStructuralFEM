using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ShellAxesViewModel : AssignmentViewModelBase<AreaObject>
{
    public ShellAxesViewModel(FormContext context) : base(context, "shells")
    {
        Angle = Add(new NumericField("Rotation about local 3, in degrees", Dimension.None, context.Units));
        Refresh();
    }

    public NumericField Angle { get; }
    public override string Help => "Turns local axes 1 and 2 about the normal, counter-clockwise seen from its tip. " +
        "The axes decide the direction of one-way floors, of directional modifiers and of shell forces.";

    protected override bool Accepts(AreaObject item) => item.Role != AreaRole.Opening;

    protected override void LoadFields() => Load(Angle, a => (double?)(a.LocalAxisDegrees ?? 0));

    protected override IEnumerable<IModelCommand> For(AreaObject target) => !Angle.IsEdited || Angle.Value == (target.LocalAxisDegrees ?? 0) ? []
        : [new AssignAreaAxes(target.Id, Angle.Value == 0 ? null : Angle.Value)];
}
