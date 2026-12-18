namespace Structural.Core.Domain;

public sealed record WallSection(ShellSectionId Id, MaterialId Material, double Thickness,
    ShellModelingType Modeling = ShellModelingType.ShellThin) : ShellSection(Id, Material, Thickness, Modeling);
