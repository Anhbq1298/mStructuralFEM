using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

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
