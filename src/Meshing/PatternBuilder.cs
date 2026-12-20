using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.Meshing;

/// <summary>Collects the analytical loads of one pattern.</summary>
internal sealed class PatternBuilder(LoadPattern pattern)
{
    private readonly List<JointLoad> joints = [];
    private readonly Dictionary<int, V3> shares = [];

    public List<FrameLoad> Frames { get; } = [];
    public List<JointMovement> Movements { get; } = [];

    /// <summary>A load of the user on a joint. It stays a record of its own.</summary>
    public void Assign(JointLoad load) => joints.Add(load);

    /// <summary>A share of a load on an area or diaphragm. The shares of one node are added up.</summary>
    public void Share(int node, V3 force) => shares[node] = shares.GetValueOrDefault(node) + force;

    /// <summary>Adds the downward force of the loads so far on each node, as if every loaded frame were simply supported.</summary>
    public void AddDownward(double[] nodes, double factor, Func<int, (int I, int J, double Length)> frame)
    {
        foreach (var load in joints) nodes[load.Node] -= factor * load.Fz;
        foreach (var (node, force) in shares) nodes[node] -= factor * force.Z;
        foreach (var load in Frames.Where(l => !l.Moment))
        {
            var (i, j, length) = frame(load.Frame);
            var (first, second) = Ends(load, length);
            nodes[i] -= factor * first;
            nodes[j] -= factor * second;
        }
    }

    /// <summary>Vertical end forces of a load on a simply supported span.</summary>
    public static (double First, double Second) Ends(FrameLoad load, double length)
    {
        if (load.IsPoint) return (load.Start.Z * (1 - load.From / length), load.Start.Z * load.From / length);
        double reach = load.To - load.From, total = (load.Start.Z + load.End.Z) * reach / 2;
        double second = (load.Start.Z * (2 * load.From + load.To) + load.End.Z * (load.From + 2 * load.To)) * reach / (6 * length);
        return (total - second, second);
    }

    public PatternLoads Build() => new(pattern.Id, pattern.SelfWeightMultiplier,
        [.. joints, .. shares.OrderBy(s => s.Key).Select(s => new JointLoad(s.Key, s.Value.X, s.Value.Y, s.Value.Z))])
    {
        Frames = [.. Frames],
        Movements = [.. Movements]
    };
}
