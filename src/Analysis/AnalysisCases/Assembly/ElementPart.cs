using Structural.Analysis.Elements;

namespace Structural.Analysis.AnalysisCases;

/// <summary>An element with its places among the model degrees of freedom and its formed stiffness.</summary>
internal sealed record ElementPart(IElement Element, int[] Dofs, double[,] Stiffness)
{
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
