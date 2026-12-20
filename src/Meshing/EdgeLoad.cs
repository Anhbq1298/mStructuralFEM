using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Width of floor in m that an edge from A to B carries. It varies linearly between two distances from A.</summary>
internal readonly record struct EdgeLoad(V3 A, V3 B, double From, double To, double Start, double End)
{
    /// <summary>Floor area that the load stands for.</summary>
    public double Area => (Start + End) / 2 * (To - From);

    public EdgeLoad Part(double from, double to) => this with { From = from, To = to, Start = At(from), End = At(to) };

    public double At(double distance) => Start + (End - Start) * (distance - From) / (To - From);
}
