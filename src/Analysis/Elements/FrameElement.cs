using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Two-node space frame with end offsets, releases and modifiers.</summary>
public sealed class FrameElement(Frame record, V3 span, IElementFormulation<Frame> formulation)
    : IElement, IWeightedElement, IFloorLoadElement, IFrameResultElement
{
    public Frame Record => record;
    public string Id => record.Id;
    public IReadOnlyList<int> Nodes { get; } = [record.I, record.J];
    public int DofsPerNode => 6;
    public double Weight => record.Material.WeightDensity * record.Width * record.Depth * span.Length();

    public double[,] Stiffness() => formulation.Matrix(record, span);

    public void AddEndMoments(double gravity, double[] applied)
    {
        if (record.FloorLoadNPerM == 0) return;
        double moment = record.FloorLoadNPerM * gravity * span.Dot(span) / 12;
        var axis = Elements.Axes(span)[2];
        for (int d = 0; d < 3; d++)
        {
            applied[6 * record.I + 3 + d] -= moment * axis[d];
            applied[6 * record.J + 3 + d] += moment * axis[d];
        }
    }

    public double[] EndForces(double[,] stiffness, double[] displacement, double gravity)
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
        if (record.FloorLoadNPerM != 0)
        {
            double length = span.Length();
            double shear = record.FloorLoadNPerM * gravity * length / 2;
            local[1] += shear;
            local[7] += shear;
            local[5] += shear * length / 6;
            local[11] -= shear * length / 6;
        }
        return local;
    }
}
