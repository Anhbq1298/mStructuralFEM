using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Three-node shell or membrane.</summary>
public sealed class TriangleElement(WallTriangle record, V3 a, V3 b, ISurfaceFormulation formulation)
    : IElement, IWeightedElement, IShellResultElement, IGeometricElement
{
    public string Id => record.Id;
    public IReadOnlyList<int> Nodes { get; } = [record.I, record.J, record.K];
    public int DofsPerNode => record.Bending == 0 ? 3 : 6;
    public double Weight => a.Cross(b).Length() * .5 * record.Thickness * record.Material.WeightDensity;
    public double[,] Stiffness() => formulation.Matrix(record, a, b);
    public ShellForces Forces(double[] displacement) => formulation.Recover(record, a, b, ElementDofs.Gather(this, displacement));

    public InitialForce InitialForce(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied)
    {
        var forces = Forces(displacement);
        return new(forces.F11, forces.F22, forces.F12);
    }

    public double[,] GeometricStiffness(InitialForce force)
    {
        var cross = a.Cross(b);
        double area = cross.Length() / 2;
        var normal = cross.Unit();
        var (one, two) = ShellGeometry.Axes(normal);
        // The slope of each shape function is the normal across the opposite side.
        V3[] slopes = [normal.Cross(b - a) * (1 / (2 * area)), normal.Cross(b * -1) * (1 / (2 * area)), normal.Cross(a) * (1 / (2 * area))];
        return ShellGeometry.Matrix(3, DofsPerNode, force, [(area, [.. slopes.Select(s => (s.Dot(one), s.Dot(two)))])]);
    }
}
