namespace Structural.Analysis.Elements;

/// <summary>An element that has self-weight. N.</summary>
public interface IWeightedElement
{
    double Weight { get; }
}
