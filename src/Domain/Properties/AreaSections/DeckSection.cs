namespace Structural.Core.Domain;

public sealed record DeckSection(ShellSectionId Id, MaterialId Material, double Thickness,
    DeckKind Kind = DeckKind.Filled, ShellModelingType Modeling = ShellModelingType.Membrane)
    : ShellSection(Id, Material, Thickness, Modeling);
