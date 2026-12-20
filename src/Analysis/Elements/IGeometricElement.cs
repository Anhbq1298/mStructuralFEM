using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>An element whose stiffness changes with the force it holds.</summary>
public interface IGeometricElement : IElement
{
    /// <param name="stiffness">Stiffness that the displacement was found with.</param>
    InitialForce InitialForce(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied);

    /// <summary>Change of the stiffness in global axes, for small rotations. Compression makes it softer.</summary>
    double[,] GeometricStiffness(InitialForce force);
}
