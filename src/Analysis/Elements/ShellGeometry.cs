using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Geometric stiffness of a flat shell that holds a constant membrane force.</summary>
internal static class ShellGeometry
{
    /// <summary>Directions of F11 and F22 in the plane of an element.</summary>
    public static (V3 One, V3 Two) Axes(V3 normal)
    {
        var up = double.Hypot(normal.X, normal.Y) <= Conventions.PanelOrientationTolerance ? new V3(0, 1, 0) : new V3(0, 0, 1);
        var one = up.Cross(normal).Unit();
        return (one, normal.Cross(one));
    }

    /// <param name="points">Area and gradients of the shape functions along the force axes, for each integration point.</param>
    public static double[,] Matrix(int nodes, int dofsPerNode, InitialForce force, IEnumerable<(double Area, (double One, double Two)[] Slopes)> points)
    {
        var k = new double[nodes * dofsPerNode, nodes * dofsPerNode];
        foreach (var (area, g) in points)
        {
            for (int a = 0; a < nodes; a++)
            for (int b = 0; b < nodes; b++)
            {
                double value = area * (force.F11 * g[a].One * g[b].One + force.F22 * g[a].Two * g[b].Two + force.F12 * (g[a].One * g[b].Two + g[a].Two * g[b].One));
                for (int d = 0; d < 3; d++) k[a * dofsPerNode + d, b * dofsPerNode + d] += value;
            }
        }
        return k;
    }
}
