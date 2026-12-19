using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Four-node shell or membrane.</summary>
public sealed class QuadElement(ShellQuad record, V3[] corners, Quad4Shell formulation) : IElement, IWeightedElement, IShellResultElement
{
    public string Id => record.Id;
    public IReadOnlyList<int> Nodes { get; } = [record.I, record.J, record.K, record.L];
    public int DofsPerNode => record.Bending == 0 ? 3 : 6;
    public double Weight => Quad4Shell.Shares(corners).Sum() * record.Thickness * record.Material.WeightDensity;
    public double[,] Stiffness() => formulation.Matrix(record, corners);
    public ShellForces Forces(double[] displacement) => formulation.Recover(record, corners, ElementDofs.Gather(this, displacement));
}
