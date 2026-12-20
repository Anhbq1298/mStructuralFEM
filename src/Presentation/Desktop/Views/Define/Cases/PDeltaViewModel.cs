using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class PDeltaViewModel : DialogViewModelBase
{
    public PDeltaViewModel(FormContext context) : base(context)
    {
        var own = context.Model.Definitions.PDelta;
        Method = Add(new ChoiceField("Method", [new("None", PDeltaMethod.None), new("Non-iterative, based on mass", PDeltaMethod.NonIterativeMass),
            new("Iterative, based on loads", PDeltaMethod.IterativeLoads)], own?.Method ?? PDeltaMethod.None));
        Tolerance = Add(new NumericField("Relative tolerance", Dimension.None, context.Units, NumericField.Positive, initial: own?.Tolerance ?? 1e-4));
        Rows = [.. context.Model.Definitions.LoadPatterns.Select(p => new AmountRow(p.Id.Value, context.Model.Definitions.NameOf(p.Id), false, Add(new NumericField(context.Model.Definitions.NameOf(p.Id), Dimension.None, context.Units,
            optional: true, initial: own?.Loads.FirstOrDefault(l => l.Pattern == p.Id)?.Factor))))];
        FieldEdited();
    }

    public ChoiceField Method { get; }
    public NumericField Tolerance { get; }
    public AmountRow[] Rows { get; }
    private bool Iterative => Method.Get<PDeltaMethod>() == PDeltaMethod.IterativeLoads;
    public override string? Blocked => base.Blocked ?? (Iterative && Rows.All(r => r.Amount.Value == null) ? "Enter a factor for at least one pattern." : null);

    protected override void FieldEdited()
    {
        if (Rows == null) return;
        Tolerance.IsEnabled = Iterative;
        foreach (var row in Rows) row.Amount.IsEnabled = Iterative;
    }

    protected override ImmutableArray<IModelCommand> Commands() => [new DefinePDelta(new(Method.Get<PDeltaMethod>(), Tolerance.Value ?? 1e-4,
        Iterative ? [.. Rows.Where(r => r.Amount.Value != null).Select(r => new PatternCaseLoad(new(r.Key), r.Amount.Value!.Value))] : []))];

    public override string Help => "Settings shared by the cases that use preset P-Delta. The iterative method needs the gravity loads that cause the effect. It updates the axial forces and the stiffness until they agree, and stops if the loads exceed a buckling load. The P-Delta run in the toolbar uses story masses.";
}
