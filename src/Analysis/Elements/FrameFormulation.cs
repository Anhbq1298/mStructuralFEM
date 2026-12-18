using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

public sealed class FrameFormulation : IElementFormulation<Frame>
{
    public double[,] Matrix(Frame element, V3 firstEdge, V3 secondEdge = default) =>
        AssignedFrame.Matrix(firstEdge, element);
}
