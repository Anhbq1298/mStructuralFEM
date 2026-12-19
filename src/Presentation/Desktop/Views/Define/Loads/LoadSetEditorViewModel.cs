using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class LoadSetEditorViewModel : DefinitionViewModelBase
{
    public LoadSetEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.UniformLoadSet, original, source, "Load set", DefinitionOptions.LoadSets(context.Model).Select(o => o.Value).OfType<string>())
    {
        var sets = context.Model.Definitions.LoadSets;
        var own = sets.IsDefault ? null : sets.FirstOrDefault(s => s.Name == (original ?? source));
        Rows = [.. context.Model.Definitions.LoadPatterns.Select(p => new AmountRow(p.Id.Value, false, Add(new NumericField(p.Id.Value, Dimension.Pressure,
            context.Units, optional: true, initial: own?.Rows.FirstOrDefault(r => r.Pattern == p.Id)?.Value))))];
    }

    public AmountRow[] Rows { get; }
    public string Unit => Context.Units.Symbol(Dimension.Pressure);
    protected override string? Problem => Rows.All(r => r.Amount.Value == null) ? "Enter a load for at least one pattern." : null;
    protected override void UnitsRefreshed() => OnPropertyChanged(nameof(Unit));

    protected override IModelCommand Define() => new DefineUniformLoadSet(new(NewName,
        [.. Rows.Where(r => r.Amount.Value != null).Select(r => new LoadSetRow(new(r.Name), r.Amount.Value!.Value))]));
    public override string Help => "Loads per area that act with gravity, positive downward. A blank pattern is left out. A change reaches every shell that uses the set.";
}
