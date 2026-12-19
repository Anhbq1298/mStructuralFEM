using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class LoadCaseEditorViewModel : DefinitionViewModelBase
{
    public LoadCaseEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.LoadCase, original, source, "CASE", (context.Model.Definitions.Cases.IsDefault ? [] : context.Model.Definitions.Cases).Select(c => c.Name))
    {
        var cases = context.Model.Definitions.Cases;
        var own = cases.IsDefault ? null : cases.FirstOrDefault(c => c.Name == (original ?? source));
        Stiffness = Add(new ChoiceField("Initial stiffness", [new("Zero initial conditions", StiffnessSource.Unstressed),
            new("Preset P-Delta settings", StiffnessSource.PresetPDelta)], own?.Stiffness.Source ?? StiffnessSource.Unstressed));
        Rows = [.. context.Model.Definitions.LoadPatterns.Select(p => new AmountRow(p.Id.Value, false, Add(new NumericField(p.Id.Value, Dimension.None, context.Units,
            optional: true, initial: own?.Loads.OfType<PatternCaseLoad>().FirstOrDefault(l => l.Pattern == p.Id)?.Factor))))];
    }

    public ChoiceField Stiffness { get; }
    public AmountRow[] Rows { get; }
    protected override string? Problem => Rows.All(r => r.Amount.Value == null) ? "Enter a scale factor for at least one pattern."
        : Stiffness.Get<StiffnessSource>() == StiffnessSource.PresetPDelta && Context.Model.Definitions.PDelta == null ? "Define the P-Delta options first." : null;

    /// <summary>Why the editor cannot hold this case, or null.</summary>
    public static string? Refuse(PhysicalModel model, string? name)
    {
        var item = model.Definitions.Cases.IsDefault ? null : model.Definitions.Cases.FirstOrDefault(c => c.Name == name);
        return item == null || item is { Options: LinearStaticOptions, Stiffness.Source: not StiffnessSource.EndOfCase } && item.Loads.All(l => l is PatternCaseLoad) &&
            item.Loads.OfType<PatternCaseLoad>().GroupBy(l => l.Pattern).All(g => g.Count() == 1)
            ? null : "Only linear static cases with one row per pattern can be edited here.";
    }

    protected override IModelCommand Define() => new DefineLoadCase(new(NewName, new(Stiffness.Get<StiffnessSource>()),
        [.. Rows.Where(r => r.Amount.Value != null).Select(r => new PatternCaseLoad(new(r.Name), r.Amount.Value!.Value))], new LinearStaticOptions()));
    public override string Help => "A linear static case sums load patterns with scale factors. A blank pattern is left out. Other case types, and P-Delta stiffness, can be stored but not run from here yet.";
}
