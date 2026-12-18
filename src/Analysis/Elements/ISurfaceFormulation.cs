using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

public interface ISurfaceFormulation : IElementFormulation<WallTriangle>
{
    ShellForces Recover(WallTriangle panel, V3 a, V3 b, double[] displacements);
}
