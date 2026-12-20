using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Four-node shell or membrane.</summary>
public sealed class QuadElement(ShellQuad record, V3[] corners, Quad4Shell formulation) : IElement, IWeightedElement, IShellResultElement, IGeometricElement
{
    public string Id => record.Id;
    public IReadOnlyList<int> Nodes { get; } = [record.I, record.J, record.K, record.L];
    public int DofsPerNode => record.Bending == 0 ? 3 : 6;
    public double Weight => Quad4Shell.Shares(corners).Sum() * record.Thickness * record.Material.WeightDensity;
    public double[,] Stiffness() => formulation.Matrix(record, corners);
    public ShellForces Forces(double[] displacement) => formulation.Recover(record, corners, ElementDofs.Gather(this, displacement));

    public InitialForce InitialForce(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied)
    {
        var forces = Forces(displacement);
        return new(forces.F11, forces.F22, forces.F12);
    }

    public double[,] GeometricStiffness(InitialForce force)
    {
        var g = new QuadGeometry(corners);
        var (one, two) = ShellGeometry.Axes(g.Normal);
        return ShellGeometry.Matrix(4, DofsPerNode, force, QuadGeometry.Points().Select(at =>
        {
            var p = g.At(at.Xi, at.Eta);
            return (p.Det, Enumerable.Range(0, 4).Select(i =>
            {
                var (x, y) = p.Gradient(QuadGeometry.Xi[i] * (1 + at.Eta * QuadGeometry.Eta[i]) / 4, QuadGeometry.Eta[i] * (1 + at.Xi * QuadGeometry.Xi[i]) / 4);
                var slope = g.Ex * x + g.Ey * y;
                return (slope.Dot(one), slope.Dot(two));
            }).ToArray());
        }));
    }
}
