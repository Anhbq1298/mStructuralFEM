using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class CombinationEditorViewModel : DefinitionViewModelBase
{
    public CombinationEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.Combination, original, source, "COMB", (context.Model.Definitions.Combinations.IsDefault ? [] : context.Model.Definitions.Combinations).Select(c => c.Name))
    {
        var d = context.Model.Definitions;
        var combinations = d.Combinations.IsDefault ? [] : d.Combinations;
        var own = combinations.FirstOrDefault(c => c.Name == (original ?? source));
        Kind = Add(new ChoiceField("Type", [new("Linear additive", CombinationKind.LinearAdd), new("Envelope", CombinationKind.Envelope),
            new("Absolute additive", CombinationKind.AbsoluteAdd), new("SRSS", CombinationKind.SRSS), new("Range additive", CombinationKind.Range)], own?.Kind ?? CombinationKind.LinearAdd));
        AmountRow Row(string name, bool nested) => new(nested ? name + "  (combination)" : name, nested, Add(new NumericField(name, Dimension.None, context.Units,
            optional: true, initial: own?.Terms.FirstOrDefault(t => t.Name == name && t.Nested == nested)?.Factor)));
        names = [.. (d.Cases.IsDefault ? [] : d.Cases).Select(c => (c.Name, false)), .. combinations.Where(c => c.Name != original).Select(c => (c.Name, true))];
        Rows = [.. names.Select(x => Row(x.Name, x.Nested))];
    }

    private readonly (string Name, bool Nested)[] names;
    public ChoiceField Kind { get; }
    public AmountRow[] Rows { get; }
    protected override string? Problem => Rows.Length == 0 ? "Define a load case first."
        : Rows.All(r => r.Amount.Value == null) ? "Enter a scale factor for at least one term." : null;

    protected override IModelCommand Define() => new DefineCombination(new(NewName, Kind.Get<CombinationKind>(),
        [.. Rows.Zip(names).Where(x => x.First.Amount.Value != null).Select(x => new CombinationTerm(x.Second.Name, x.First.Amount.Value!.Value, x.Second.Nested))]));
    public override string Help => "Linear adds the terms. Envelope keeps the largest and smallest value. A blank term is left out. A combination may use other combinations but never itself.";
}
