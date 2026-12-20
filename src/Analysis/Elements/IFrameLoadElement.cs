using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>An element that carries loads between its nodes.</summary>
public interface IFrameLoadElement
{
    /// <summary>Global nodal loads that move the nodes as the given loads do. Two nodes with force and moment.</summary>
    double[] NodalLoads(IReadOnlyList<FrameLoad> loads);

    /// <summary>Local force of the loads before a section, and their moment about its centre. After includes a point load at the section.</summary>
    (V3 Force, V3 Moment) Before(double distance, bool after, IReadOnlyList<FrameLoad> loads);
}
