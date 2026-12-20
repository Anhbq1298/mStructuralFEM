using Structural.Analysis.Elements;
using Structural.Core.Domain;

namespace Verification;

/// <summary>An element the product does not have. It shows that a new kind needs only a record and a catalog entry.</summary>
internal sealed record GroundSpring(string Id, int Node, V3 Stiffness, double Weight) : IAnalyticalElement
{
    public sealed class Element(GroundSpring record) : IElement, IWeightedElement
    {
        public string Id => record.Id;
        public IReadOnlyList<int> Nodes { get; } = [record.Node];
        public int DofsPerNode => 3;
        public double Weight => record.Weight;

        public double[,] Stiffness() => new[,]
        {
            { record.Stiffness.X, 0, 0 },
            { 0, record.Stiffness.Y, 0 },
            { 0, 0, record.Stiffness.Z }
        };
    }
}
