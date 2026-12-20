namespace Structural.Analysis.Elements;

/// <summary>One finite element in its place. Everything beyond stiffness is a separate interface, so an element states only what it supports.</summary>
public interface IElement
{
    string Id { get; }
    IReadOnlyList<int> Nodes { get; }
    /// <summary>Leading degrees of freedom used at each node, in the order UX, UY, UZ, RX, RY, RZ. 3 or 6.</summary>
    int DofsPerNode { get; }
    /// <summary>Symmetric stiffness in global axes.</summary>
    double[,] Stiffness();
}
