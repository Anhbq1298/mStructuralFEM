namespace Structural.Core.Domain;

public sealed record GeneralSection(FrameSectionId Id, MaterialId Material, double Area, double As2,
    double As3, double J, double I22, double I33) : FrameSection(Id, Material);
