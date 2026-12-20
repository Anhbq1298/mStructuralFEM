using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>An element that reports end forces of a frame.</summary>
public interface IFrameResultElement
{
    Frame Record { get; }
    /// <summary>Twelve local end forces from the global displacements of the model and the loads between the ends.</summary>
    double[] EndForces(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied);
}
