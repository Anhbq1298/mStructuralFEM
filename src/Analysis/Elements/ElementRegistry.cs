using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

// Explicit slots make replacement scoped to a solver instance.
public sealed record ElementRegistry(IElementFormulation<Frame> Frame, ISurfaceFormulation Membrane,
    ISurfaceFormulation Dkt)
{
    public static ElementRegistry Default { get; } = new(new FrameFormulation(),
        new TriangleFormulation(false), new TriangleFormulation(true));

    public ISurfaceFormulation Thick { get; init; } = new Mitc3();

    public Quad4Shell Quad { get; init; } = new();

    public ISurfaceFormulation For(WallTriangle panel) => panel.Thick ? Thick : panel.Bending == 0 ? Membrane : Dkt;
}
