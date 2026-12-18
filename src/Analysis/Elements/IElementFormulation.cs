using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

public interface IElementFormulation<T>
{
    double[,] Matrix(T element, V3 firstEdge, V3 secondEdge = default);
}
