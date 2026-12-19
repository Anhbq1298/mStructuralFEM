using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Two-node bar with axial stiffness only.</summary>
public sealed class TrussElement : IElement
{
    private readonly double stiffness;
    private readonly double[] direction;

    public TrussElement(string id, int i, int j, V3 span, double axialRigidity)
    {
        double length = span.Length();
        stiffness = axialRigidity / length;
        if (!double.IsFinite(stiffness) || stiffness <= 0) throw new ArithmeticException("Invalid stiffness.");
        Id = id;
        Nodes = [i, j];
        direction = [-span.X / length, -span.Y / length, -span.Z / length, span.X / length, span.Y / length, span.Z / length];
    }

    public string Id { get; }
    public IReadOnlyList<int> Nodes { get; }
    public int DofsPerNode => 3;

    public double[,] Stiffness()
    {
        var k = new double[6, 6];
        for (int p = 0; p < 6; p++)
        for (int q = p; q < 6; q++) k[q, p] = k[p, q] = stiffness * direction[p] * direction[q];
        return k;
    }

    /// <summary>Axial force from six global displacements per node. Tension is positive.</summary>
    public double Axial(double[] displacement) => stiffness * direction.Select((d, i) => d * displacement[6 * Nodes[i / 3] + i % 3]).Sum();

    /// <summary>Adds the end forces that go with an axial force to six global components per node.</summary>
    public void AddForces(double axial, double[] force)
    {
        for (int i = 0; i < 6; i++) force[6 * Nodes[i / 3] + i % 3] += direction[i] * axial;
    }
}
