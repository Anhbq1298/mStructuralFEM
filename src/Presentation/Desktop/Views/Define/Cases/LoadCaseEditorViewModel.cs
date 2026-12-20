using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class LoadCaseEditorViewModel : DefinitionViewModelBase
{
    public LoadCaseEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.LoadCase, original, source, "CASE")
    {
        var cases = context.Model.Definitions.Cases;
        var own = cases.IsDefault ? null : cases.FirstOrDefault(c => c.Name == (original ?? source));
        Kind = Add(new ChoiceField("Type", [new("Linear static", Static), new("Modal, eigenvectors", Modal)], own?.Options is ModalOptions ? Modal : Static));
        modal = own?.Options as ModalOptions ?? new(6);
        Modes = Add(new NumericField("Number of modes", Dimension.None, context.Units, v => v is >= 1 and <= 32 && v == Math.Floor(v) ? null : "Enter a whole number from 1 to 32.", initial: modal.MaximumModes));
        Stiffness = Add(new ChoiceField("Initial stiffness", [new("Zero initial conditions", StiffnessSource.Unstressed),
            new("Preset P-Delta settings", StiffnessSource.PresetPDelta)], own?.Stiffness.Source ?? StiffnessSource.Unstressed));
        Rows = [.. context.Model.Definitions.LoadPatterns.Select(p => new AmountRow(p.Id.Value, context.Model.Definitions.NameOf(p.Id), false, Add(new NumericField(context.Model.Definitions.NameOf(p.Id), Dimension.None, context.Units,
            optional: true, initial: own?.Loads.OfType<PatternCaseLoad>().FirstOrDefault(l => l.Pattern == p.Id)?.Factor))))];
        FieldEdited();
    }

    private const string Static = "Static";
    private const string Modal = "Modal";
    private readonly ModalOptions modal;

    public ChoiceField Kind { get; }
    public NumericField Modes { get; }
    public bool IsModal => Kind.Name == Modal;
    public bool IsStatic => !IsModal;

    public ChoiceField Stiffness { get; }
    public AmountRow[] Rows { get; }
    protected override string? Problem => IsStatic && Rows.All(r => r.Amount.Value == null) ? "Enter a scale factor for at least one pattern."
        : Stiffness.Get<StiffnessSource>() == StiffnessSource.PresetPDelta && Context.Model.Definitions.PDelta == null ? "Define the P-Delta options first." : null;

    protected override void FieldEdited()
    {
        Modes.IsEnabled = IsModal;
        foreach (var row in Rows) row.Amount.IsEnabled = IsStatic;
        OnPropertyChanged(nameof(IsModal));
        OnPropertyChanged(nameof(IsStatic));
    }

    /// <summary>Why the editor cannot hold this case, or null.</summary>
    public static string? Refuse(PhysicalModel model, string? name)
    {
        var item = model.Definitions.Cases.IsDefault ? null : model.Definitions.Cases.FirstOrDefault(c => c.Name == name);
        return item == null || item is { Options: ModalOptions { Method: ModalMethod.Eigen, ShiftHz: 0, CutoffHz: 0 }, Stiffness.Source: not StiffnessSource.EndOfCase, Loads.IsEmpty: true } || item is { Options: LinearStaticOptions, Stiffness.Source: not StiffnessSource.EndOfCase } && item.Loads.All(l => l is PatternCaseLoad) &&
            item.Loads.OfType<PatternCaseLoad>().GroupBy(l => l.Pattern).All(g => g.Count() == 1)
            ? null : "Only linear static cases with one row per pattern, and eigenvector modal cases, can be edited here.";
    }

    protected override IModelCommand Define() => new DefineLoadCase(new(Key, new(Stiffness.Get<StiffnessSource>()),
        IsModal ? [] :
        [.. Rows.Where(r => r.Amount.Value != null).Select(r => new PatternCaseLoad(new(r.Key), r.Amount.Value!.Value))], IsModal ? modal with { MaximumModes = (int)Modes.Value!, MinimumModes = Math.Min(modal.MinimumModes, (int)Modes.Value!) } : new LinearStaticOptions()));
    public override string Help => "A linear static case sums load patterns with scale factors. A blank pattern is left out. A modal case finds the lowest periods of the mass source and has no loads. P-Delta stiffness runs when the P-Delta options use the method based on mass.";
}
