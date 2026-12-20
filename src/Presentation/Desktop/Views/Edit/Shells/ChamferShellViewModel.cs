using Structural.Application.Commands;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ChamferShellViewModel : GeometryViewModelBase<AreaObject>
{
    public ChamferShellViewModel(FormContext context) : base(context, "shells")
    {
        Corner = Add(new NumericField("Corner number", Dimension.None, context.Units, Whole, initial: 1));
        Back = Add(new NumericField("Distance before the corner", Dimension.Distance, context.Units, NumericField.Positive, initial: 0.5));
        Ahead = Add(new NumericField("Distance after the corner", Dimension.Distance, context.Units, NumericField.Positive, initial: 0.5));
        Refresh();
    }

    public NumericField Corner { get; }
    public NumericField Back { get; }
    public NumericField Ahead { get; }
    public override string Help => "Cuts one corner off each selected shell. Corners are numbered from 1 in drawing order.";

    protected override IEnumerable<IModelCommand> Edits() => Targets.Select(t => new ChamferArea(t.Id, (int)Corner.Value!.Value - 1, Back.Value!.Value, Ahead.Value!.Value));
}
