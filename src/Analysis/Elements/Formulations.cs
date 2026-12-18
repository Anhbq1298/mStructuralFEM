using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

public interface IElementFormulation<T>
{
    double[,] Matrix(T element, V3 firstEdge, V3 secondEdge = default);
}

public interface ISurfaceFormulation : IElementFormulation<WallTriangle>
{
    ShellForces Recover(WallTriangle panel, V3 a, V3 b, double[] displacements);
}

public sealed class FrameFormulation : IElementFormulation<Frame>
{
    public double[,] Matrix(Frame element, V3 firstEdge, V3 secondEdge = default) =>
        AssignedFrame.Matrix(firstEdge, element);
}

public sealed class TriangleFormulation(bool bending) : ISurfaceFormulation
{
    public double[,] Matrix(WallTriangle element, V3 firstEdge, V3 secondEdge = default)
    {
        if (!double.IsFinite(element.Bending) || element.Bending < 0 || bending != (element.Bending > 0))
        {
            throw new InvalidDataException("Invalid bending scale for this triangle formulation.");
        }
        return bending ? ThinShell.Matrix(firstEdge, secondEdge, element) :
            Elements.Membrane(firstEdge, secondEdge, element.Material, element.Thickness * element.MembraneScale);
    }

    public ShellForces Recover(WallTriangle panel, V3 a, V3 b, double[] displacements) =>
        ThinShell.Recover(a, b, panel, displacements);
}

// Explicit slots make replacement scoped to a solver instance.
public sealed record ElementRegistry(IElementFormulation<Frame> Frame, ISurfaceFormulation Membrane,
    ISurfaceFormulation Dkt)
{
    public static ElementRegistry Default { get; } = new(new FrameFormulation(),
        new TriangleFormulation(false), new TriangleFormulation(true));

    public ISurfaceFormulation Thick { get; init; } = new Mitc3();

    public ISurfaceFormulation For(WallTriangle panel) => panel.Thick ? Thick : panel.Bending == 0 ? Membrane : Dkt;
}

public readonly record struct ShellForces(double F11, double F22, double F12,
    double M11, double M22, double M12, double V13, double V23);
