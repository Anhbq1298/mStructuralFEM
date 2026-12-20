using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>Uncoupled springs between one node and the ground.</summary>
public sealed class SpringElement : IElement, IGroundElement
{
    private readonly double[] stiffness;

    public SpringElement(JointSpring record)
    {
        stiffness = record.Stiffness.Components();
        if (stiffness.Any(k => !(k >= 0) || !double.IsFinite(k))) throw new InvalidDataException($"MS1605 Invalid spring stiffness in {record.Id}.");
        Id = record.Id;
        Nodes = [record.Node];
    }

    public string Id { get; }
    public IReadOnlyList<int> Nodes { get; }
    public int DofsPerNode => 6;

    public double[,] Stiffness()
    {
        var k = new double[6, 6];
        for (int i = 0; i < 6; i++) k[i, i] = stiffness[i];
        return k;
    }
}
