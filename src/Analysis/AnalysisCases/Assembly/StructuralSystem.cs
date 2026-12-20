using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Assembled stiffness and mass of one model, before any load.</summary>
internal sealed class StructuralSystem(Building building, ElementPart[] parts, DofMap dofs, Sparse stiffness, double[] mass,
    double[] inertia, double[] weights, double[] correction)
{
    public Building Building => building;
    public IReadOnlyList<ElementPart> Parts => parts;
    public DofMap Dofs => dofs;
    public Sparse Stiffness => stiffness;
    /// <summary>Lateral mass of each node in kg, without added joint mass. Its weight drives story P-Delta.</summary>
    public double[] Mass => mass;
    /// <summary>Mass of every degree of freedom in kg and kg m2, with added joint mass.</summary>
    public double[] Inertia => inertia;

    /// <summary>Downward weight of each node in N, for one g.</summary>
    public double[] Weights => weights;

    /// <summary>This elastic system with the geometric stiffness of one initial force per element.</summary>
    public StructuralSystem Under(InitialForce[] forces, CancellationToken token)
    {
        if (correction.Any(c => c != 0)) throw new NotSupportedException("MS1603 A model with a diagonal correction has no P-Delta from loads.");
        ElementPart[] changed = [.. parts.Select((p, i) => p.Under(forces[i]))];
        var k = new Sparse(dofs.Size);
        foreach (var part in changed)
        {
            token.ThrowIfCancellationRequested();
            dofs.Assemble(k, part.Dofs, part.Stiffness);
        }
        return new(building, changed, dofs, k, mass, inertia, weights, correction);
    }

    /// <summary>Models without an automatic mesh keep the given order, so their stored results do not change.</summary>
    public ILinearFactor Factorize(CancellationToken token) =>
        building.Quads.IsDefaultOrEmpty ? stiffness.Factorize(token) : stiffness.FactorizeReduced(0, token);

    public V3 Position(int node) => building.Nodes[node].Position;

    /// <summary>Nodal forces that hold the given displacements, without geometric terms.</summary>
    public double[] Force(double[] u)
    {
        var force = new double[6 * building.Nodes.Length];
        foreach (var (_, ids, matrix) in parts)
        {
            for (int i = 0; i < ids.Length; i++)
            for (int j = 0; j < ids.Length; j++) force[ids[i]] += matrix[i, j] * u[ids[j]];
        }
        return force;
    }

    /// <summary>Adds the forces of the diagonal correction that a prepared model declares.</summary>
    public void AddCorrection(double[] u, double[] force)
    {
        for (int i = 0; i < force.Length; i++) force[i] += correction[i] * u[i];
    }
}
