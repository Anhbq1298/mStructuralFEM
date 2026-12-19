using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ShellSectionEditorViewModel : DefinitionViewModelBase
{
    public ShellSectionEditorViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.ShellSection, original, source, "Slab", context.Model.Definitions.ShellSections.Select(s => s.Id.Value))
    {
        own = context.Model.Definitions.ShellSections.FirstOrDefault(s => s.Id.Value == (original ?? source));
        Category = Add(new ChoiceField("Category", [new("Slab", 0), new("Wall", 1), new("Deck", 2)], own is WallSection ? 1 : own is DeckSection ? 2 : 0));
        Material = Add(new ChoiceField("Material", DefinitionOptions.Materials(context.Model), own?.Material ?? context.Model.Definitions.Materials.FirstOrDefault()?.Id));
        Modeling = Add(new ChoiceField("Modelling type", EnumOptions.Of<ShellModelingType>(), own?.Modeling ?? ShellModelingType.ShellThin));
        Thickness = Add(new NumericField("Thickness", Dimension.Distance, context.Units, NumericField.Positive, initial: own?.Thickness ?? 0.2));
        Distribution = Add(new ChoiceField("Gravity load distribution", [new("Automatic", ChoiceField.None), .. EnumOptions.Of<GravityDistribution>()],
            own?.Distribution is { } way ? way : ChoiceField.None));
        var factors = (own?.Modifiers ?? ShellModifiers.One).Components();
        Modifiers = [.. new[] { "Membrane f11", "Membrane f22", "Membrane f12", "Bending m11", "Bending m22", "Bending m12", "Shear v13", "Shear v23", "Mass", "Weight" }
            .Select((title, i) => Add(new NumericField(title, Dimension.None, context.Units, i < 8 ? NumericField.Positive : NumericField.Nonnegative, initial: factors[i])))];
        Color = Add(new TextField("Display colour, #RRGGBB", own?.Color ?? "", true));
    }

    private readonly ShellSection? own;
    public ChoiceField Category { get; }
    public ChoiceField Material { get; }
    public ChoiceField Modeling { get; }
    public NumericField Thickness { get; }
    public ChoiceField Distribution { get; }
    public NumericField[] Modifiers { get; }
    public TextField Color { get; }
    protected override string? Problem => Material.Value == null ? "Define a material first." : null;

    protected override IModelCommand Define()
    {
        var id = new ShellSectionId(NewName);
        var material = Material.Get<MaterialId>();
        var modeling = Modeling.Get<ShellModelingType>();
        double t = Thickness.Value!.Value;
        var m = Modifiers.Select(x => x.Value!.Value).ToArray();
        var factors = new ShellModifiers(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9]);
        // The slab or deck kind has no field here, so it stays as it was.
        ShellSection section = Category.Get<int>() switch
        {
            1 => new WallSection(id, material, t, modeling),
            2 => new DeckSection(id, material, t, (own as DeckSection)?.Kind ?? DeckKind.Filled, modeling),
            _ => new SlabSection(id, material, t, modeling, (own as SlabSection)?.Kind ?? SlabKind.Slab)
        };
        return new DefineShellSection(section with
        {
            Modifiers = factors == ShellModifiers.One ? null : factors,
            Distribution = Distribution.Value is GravityDistribution way ? way : null,
            Color = ColorOf(Color)
        });
    }
    public override string Help => "A membrane floor passes its load to supporting beams and walls. One-way spans along local axis 1. A chosen distribution can be stored but not analysed yet. Modifiers here multiply the modifiers of each shell.";
}
