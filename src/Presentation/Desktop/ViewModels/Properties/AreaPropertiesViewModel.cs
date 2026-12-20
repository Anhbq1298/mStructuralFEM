using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Section, behavior and stiffness scales of one floor or wall.</summary>
internal sealed class AreaPropertiesViewModel : PropertyFormViewModel
{
    private readonly AreaObject area;

    public AreaPropertiesViewModel(FormContext context, AreaObject area) : base(context, $"{area.Label}   /   {context.Model.Definitions.NameOf(area.Story)}")
    {
        this.area = area;
        Section = Add(new ChoiceField("Shell section", DefinitionOptions.ShellSections(context.Model, area.IsWall), area.Section));
        Modeling = Add(new ChoiceField("Behavior", [new("Use section", ChoiceField.None), .. EnumOptions.Of<ShellModelingType>()], ChoiceField.None));
        Membrane = Factor("Membrane scale", area.MembraneScale);
        Bending = Factor("Bending scale", area.BendingScale);
        Groups = [new("Section", [Section, Modeling]), new("Stiffness factors", [Membrane, Bending])];
        if (area.IsWall) return;
        Diaphragm = Add(new ChoiceField("Diaphragm", DefinitionOptions.Diaphragms(context.Model), area.Diaphragm ?? ChoiceField.None));
        Groups = [Groups[0], new("Diaphragm", [Diaphragm]), Groups[1]];
    }

    public ChoiceField Section { get; }
    public ChoiceField Modeling { get; }
    public ChoiceField? Diaphragm { get; }
    public NumericField Membrane { get; }
    public NumericField Bending { get; }

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var commands = ImmutableArray.CreateBuilder<IModelCommand>();
        if (Section.IsEdited || Modeling.IsEdited || Diaphragm?.IsEdited == true)
        {
            commands.Add(new AssignAreaBehavior(area.Id, Section.Get<ShellSectionId>(), Modeling.Value is ShellModelingType type ? type : null, Diaphragm?.Name));
        }
        // Unchanged scales must not overwrite directional modifiers set elsewhere.
        if (Membrane.IsEdited || Bending.IsEdited) commands.Add(new AssignShellModifiers(area.Id, Membrane.Value!.Value, Bending.Value!.Value));
        return commands.ToImmutable();
    }
}
