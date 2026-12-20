namespace Structural.Analysis.Elements;

/// <summary>Places of element degrees of freedom among six per model node.</summary>
public static class ElementDofs
{
    public static int[] Of(IElement element) => [.. element.Nodes.SelectMany(n => Enumerable.Range(6 * n, element.DofsPerNode))];

    public static double[] Gather(IElement element, double[] displacement) => [.. Of(element).Select(i => displacement[i])];
}
