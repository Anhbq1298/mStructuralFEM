namespace Structural.Core.Domain;

public sealed record RectangleSection(FrameSectionId Id, MaterialId Material, double Width, double Depth)
    : FrameSection(Id, Material);
