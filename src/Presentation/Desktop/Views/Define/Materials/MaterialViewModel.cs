using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class MaterialViewModel : DefinitionViewModelBase
{
    public MaterialViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.Material, original, source, "Material", context.Model.Definitions.Materials.Select(m => m.Id.Value))
    {
        var own = context.Model.Definitions.Materials.FirstOrDefault(m => m.Id.Value == (original ?? source));
        loaded = original == null ? null : own;
        Kind = Add(new ChoiceField("Type", EnumOptions.Of<MaterialKind>(), own?.Kind ?? MaterialKind.Concrete));
        E = Add(new NumericField("Elastic modulus E", Dimension.Pressure, context.Units, NumericField.Positive, initial: own?.E ?? 30e9));
        Nu = Add(new NumericField("Poisson ratio", Dimension.None, context.Units, v => v is >= 0 and < 0.5 ? null : "Enter a value from 0 to below 0.5.", initial: own?.Nu ?? 0.2));
        Weight = Add(new NumericField("Weight density", Dimension.UnitWeight, context.Units, NumericField.Nonnegative, initial: own?.WeightDensity ?? 25000));
        Fc = Strength("Concrete strength fck", own?.Fc);
        Fy = Strength("Yield strength", own?.Fy);
        Fu = Strength("Ultimate strength", own?.Fu);
        Color = Add(new TextField("Display colour, #RRGGBB", own?.Color ?? "", true));
    }

    private readonly Material? loaded;
    public ChoiceField Kind { get; }
    public NumericField E { get; }
    public NumericField Nu { get; }
    public NumericField Weight { get; }
    public NumericField Fc { get; }
    public NumericField Fy { get; }
    public NumericField Fu { get; }
    public TextField Color { get; }

    private NumericField Strength(string label, double? value) =>
        Add(new NumericField(label, Dimension.Pressure, Context.Units, NumericField.Positive, true, value));

    // An unchanged weight keeps a mass density that was set on its own.
    protected override IModelCommand Define() => new DefineMaterial(new(new(NewName), Kind.Get<MaterialKind>(), E.Value!.Value, Nu.Value!.Value,
        Weight.Value!.Value, loaded != null && !Weight.IsEdited ? loaded.MassDensity : Weight.Value.Value / 9.80665, Fc.Value, Fy.Value, Fu.Value) { Color = ColorOf(Color) });
    public override string Help => "The mass density follows from the weight density and standard gravity. Strengths are optional and are not used by the analysis.";
}
