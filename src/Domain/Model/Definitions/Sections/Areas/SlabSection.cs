namespace Structural.Core.Domain;

public sealed record SlabSection(ShellSectionId Id, MaterialId Material, double Thickness,
    ShellModelingType Modeling = ShellModelingType.ShellThin, SlabKind Kind = SlabKind.Slab)
    : ShellSection(Id, Material, Thickness, Modeling);
