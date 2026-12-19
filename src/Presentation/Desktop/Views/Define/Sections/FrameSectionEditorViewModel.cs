using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class FrameSectionEditorViewModel : DefinitionViewModelBase
{
    public FrameSectionEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.FrameSection, original, source, "Section", context.Model.Definitions.FrameSections.Select(s => s.Id.Value))
    {
        var own = context.Model.Definitions.FrameSections.FirstOrDefault(s => s.Id.Value == (original ?? source));
        var rectangle = own as RectangleSection;
        var general = own as GeneralSection;
        Material = Add(new ChoiceField("Material", DefinitionOptions.Materials(context.Model), own?.Material ?? context.Model.Definitions.Materials.FirstOrDefault()?.Id));
        Shape = Add(new ChoiceField("Shape", [new("Rectangle", false), new("General", true)], general != null));
        Sizes = [Size("Depth", 1, rectangle?.Depth ?? 0.6), Size("Width", 1, rectangle?.Width ?? 0.3)];
        Properties = [Size("Area", 2, general?.Area), Size("Shear area 2", 2, general?.As2), Size("Shear area 3", 2, general?.As3),
            Size("Torsion J", 4, general?.J), Size("Inertia 22", 4, general?.I22), Size("Inertia 33", 4, general?.I33)];
        var factors = (own?.Modifiers ?? new()).Components();
        Modifiers = [.. new[] { "Area", "Shear area 2", "Shear area 3", "Torsion J", "Inertia 22", "Inertia 33", "Mass", "Weight" }.Select((title, i) =>
            Add(new NumericField(title, Dimension.None, context.Units, i < 6 ? NumericField.Positive : NumericField.Nonnegative, initial: factors[i])))];
        Color = Add(new TextField("Display colour, #RRGGBB", own?.Color ?? "", true));
        FieldEdited();
    }

    public ChoiceField Material { get; }
    public ChoiceField Shape { get; }
    public NumericField[] Sizes { get; }
    public NumericField[] Properties { get; }
    public NumericField[] Modifiers { get; }
    public TextField Color { get; }
    public bool IsGeneral => Shape.Get<bool>();
    public bool IsRectangle => !IsGeneral;
    protected override string? Problem => Material.Value == null ? "Define a material first."
        : IsGeneral && Properties.Any(p => p.Value == null) ? "Enter every section property." : null;

    private NumericField Size(string label, int power, double? value) =>
        Add(new NumericField(label, new(0, power), Context.Units, NumericField.Positive, power > 1, value));

    protected override void FieldEdited()
    {
        foreach (var field in Sizes ?? []) field.IsEnabled = IsRectangle;
        foreach (var field in Properties ?? []) field.IsEnabled = IsGeneral;
        OnPropertyChanged(nameof(IsGeneral));
        OnPropertyChanged(nameof(IsRectangle));
    }

    protected override IModelCommand Define()
    {
        var material = Material.Get<MaterialId>();
        var p = Properties.Select(x => x.Value ?? 0).ToArray();
        var m = Modifiers.Select(x => x.Value!.Value).ToArray();
        var factors = new FrameModifiers(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7]);
        FrameSection section = IsGeneral ? new GeneralSection(new(NewName), material, p[0], p[1], p[2], p[3], p[4], p[5])
            : new RectangleSection(new(NewName), material, Sizes[1].Value!.Value, Sizes[0].Value!.Value);
        return new DefineFrameSection(section with { Modifiers = factors == new FrameModifiers() ? null : factors, Color = ColorOf(Color) });
    }
    public override string Help => "Depth lies along local axis 2 and width along local axis 3. A general section takes its properties directly. Modifiers here multiply the modifiers of each frame.";
}
