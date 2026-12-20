using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Two-node bar with axial stiffness only. Its joints get no rotational stiffness from it.</summary>
public sealed class TrussElement : IElement, IWeightedElement, IFrameResultElement, IGeometricElement
{
    private readonly double stiffness;
    private readonly double length;
    private readonly double[] direction;

    public TrussElement(Frame record, V3 span)
    {
        length = span.Length();
        double area = record.Width * record.Depth;
        stiffness = record.Material.E * area * (record.Factors?.Axial ?? 1) / length;
        if (!double.IsFinite(stiffness) || stiffness <= 0) throw new ArithmeticException("Invalid stiffness.");
        Record = record;
        Nodes = [record.I, record.J];
        Weight = record.Material.WeightDensity * area * length;
        direction = [-span.X / length, -span.Y / length, -span.Z / length, span.X / length, span.Y / length, span.Z / length];
    }

    public Frame Record { get; }
    public string Id => Record.Id;
    public double Weight { get; }
    public IReadOnlyList<int> Nodes { get; }
    public int DofsPerNode => 3;

    public double[,] Stiffness()
    {
        var k = new double[6, 6];
        for (int p = 0; p < 6; p++)
        for (int q = p; q < 6; q++) k[q, p] = k[p, q] = stiffness * direction[p] * direction[q];
        return k;
    }

    public InitialForce InitialForce(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied) => new(Axial(displacement));

    /// <summary>A string resists movement across its axis.</summary>
    public double[,] GeometricStiffness(InitialForce force)
    {
        var k = new double[6, 6];
        for (int p = 0; p < 6; p++)
        for (int q = 0; q < 6; q++)
        {
            double across = (p % 3 == q % 3 ? 1 : 0) - direction[p % 3] * direction[q % 3];
            k[p, q] = force.F11 / length * (p / 3 == q / 3 ? across : -across);
        }
        return k;
    }

    /// <summary>Axial force from six global displacements per node. Tension is positive.</summary>
    public double Axial(double[] displacement) => stiffness * direction.Select((d, i) => d * displacement[6 * Nodes[i / 3] + i % 3]).Sum();

    public double[] EndForces(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied)
    {
        if (applied.Count > 0) throw new InvalidDataException($"MS1603 Truss member {Id} takes loads at its joints only.");
        double axial = Axial(displacement);
        return [-axial, 0, 0, 0, 0, 0, axial, 0, 0, 0, 0, 0];
    }
}
