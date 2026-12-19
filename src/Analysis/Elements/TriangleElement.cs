using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Three-node shell or membrane.</summary>
public sealed class TriangleElement(WallTriangle record, V3 a, V3 b, ISurfaceFormulation formulation)
    : IElement, IWeightedElement, IShellResultElement
{
    public string Id => record.Id;
    public IReadOnlyList<int> Nodes { get; } = [record.I, record.J, record.K];
    public int DofsPerNode => record.Bending == 0 ? 3 : 6;
    public double Weight => a.Cross(b).Length() * .5 * record.Thickness * record.Material.WeightDensity;
    public double[,] Stiffness() => formulation.Matrix(record, a, b);
    public ShellForces Forces(double[] displacement) => formulation.Recover(record, a, b, ElementDofs.Gather(this, displacement));
}
