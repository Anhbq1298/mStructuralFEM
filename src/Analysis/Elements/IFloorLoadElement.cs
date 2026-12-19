namespace Structural.Analysis.Elements;

/// <summary>An element that carries a floor line load between its nodes.</summary>
public interface IFloorLoadElement
{
    /// <summary>Adds the end moments of the line load to the applied nodal loads. The end forces are already nodal loads.</summary>
    void AddEndMoments(double gravity, double[] applied);
}
