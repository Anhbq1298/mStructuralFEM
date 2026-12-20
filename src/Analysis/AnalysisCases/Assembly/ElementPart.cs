using Structural.Analysis.Elements;

namespace Structural.Analysis.AnalysisCases;

/// <summary>An element with its places among the model degrees of freedom and its formed stiffness.</summary>
internal sealed record ElementPart(IElement Element, int[] Dofs, double[,] Stiffness)
{
    /// <summary>Force behind the geometric part of the stiffness, or zero.</summary>
    public InitialForce Initial { get; private init; }

    /// <summary>The element with its elastic and geometric stiffness added.</summary>
    public ElementPart Under(InitialForce force)
    {
        if (force == default || Element is not IGeometricElement element) return this;
        var sum = element.GeometricStiffness(force);
        for (int i = 0; i < Dofs.Length; i++)
        for (int j = 0; j < Dofs.Length; j++) sum[i, j] += Stiffness[i, j];
        return this with { Stiffness = sum, Initial = force };
    }

    public static ElementPart Form(IElement element)
    {
        var matrix = element.Stiffness();
        int size = element.DofsPerNode * element.Nodes.Count;
        if (matrix.GetLength(0) != size || matrix.GetLength(1) != size)
        {
            throw new InvalidDataException("Unexpected formulation matrix size.");
        }
        return new(element, ElementDofs.Of(element), matrix);
    }
}
