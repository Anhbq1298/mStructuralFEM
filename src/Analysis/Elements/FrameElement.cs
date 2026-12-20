using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Two-node space frame with end offsets, releases and modifiers.</summary>
public sealed class FrameElement(Frame record, V3 span, IElementFormulation<Frame> formulation)
    : IElement, IWeightedElement, IFrameLoadElement, IFrameResultElement
{
    private readonly FrameSpan loads = new(record, span);

    public Frame Record => record;
    public string Id => record.Id;
    public IReadOnlyList<int> Nodes { get; } = [record.I, record.J];
    public int DofsPerNode => 6;
    public double Weight => record.Material.WeightDensity * record.Width * record.Depth * span.Length();
    public double[,] Stiffness() => formulation.Matrix(record, span);

    public double[] NodalLoads(IReadOnlyList<FrameLoad> applied) => loads.NodalLoads(applied);

    public (V3 Force, V3 Moment) Before(double distance, bool after, IReadOnlyList<FrameLoad> applied) => loads.Before(distance, after, applied);

    public double[] EndForces(double[,] stiffness, double[] displacement, IReadOnlyList<FrameLoad> applied)
    {
        var axes = Elements.Axes(span, record.Factors?.Angle ?? 0);
        var local = new double[12];
        for (int i = 0; i < 12; i++)
        {
            for (int j = 0; j < 12; j++)
            {
                double u = displacement[6 * Nodes[j / 6] + j % 6];
                for (int d = 0; d < 3; d++) local[i] += axes[i % 3][d] * stiffness[i - i % 3 + d, j] * u;
            }
        }
        if (applied.Count == 0) return local;
        var nodal = loads.NodalLoads(applied);
        for (int i = 0; i < 12; i++)
        for (int d = 0; d < 3; d++) local[i] -= axes[i % 3][d] * nodal[i - i % 3 + d];
        return local;
    }
}
