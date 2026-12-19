using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class MassSourceViewModel : DialogViewModelBase
{
    public MassSourceViewModel(FormContext context) : base(context)
    {
        own = context.Model.Definitions.MassSource;
        Rows = [.. context.Model.Definitions.LoadPatterns.Where(p => p.SelfWeightMultiplier == 0).Select(p => new AmountRow(p.Id.Value, context.Model.Definitions.NameOf(p.Id), false, Add(new NumericField(context.Model.Definitions.NameOf(p.Id),
            Dimension.None, context.Units, NumericField.Nonnegative, true, own.Loads.IsDefault ? null : own.Loads.FirstOrDefault(l => l.Pattern == p.Id)?.Factor))))];
    }

    private readonly MassSource own;
    public string Source => own.Name;
    public AmountRow[] Rows { get; }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        ImmutableArray<MassLoad> loads = [.. Rows.Where(r => r.Amount.Value is > 0).Select(r => new MassLoad(new(r.Key), r.Amount.Value!.Value))];
        return [new DefineMassSource(own with { Loads = loads.IsEmpty ? default : loads })];
    }

    public override string Help => "Element mass always counts. A factor on a pattern adds its gravity loads as mass, for example 0.3 of the live load. A pattern with self-weight cannot be added, because element mass already holds it. Mass from loads can be stored but not analysed yet.";
}
