namespace Structural.Analysis.Meshing;

/// <summary>
/// One part of an area without lines inside, except those that end in it. Walks keep the region on their left.
/// Inner walks go round openings and loose lines. Points are columns that touch no line.
/// </summary>
internal sealed class MeshRegion
{
    private const double Corner = 160 * Math.PI / 180;
    private const double Straight = Math.PI / 180;

    private readonly P2[] rim;
    private readonly List<P2[]> holes = [];
    private readonly double[] angles;

    public MeshRegion(AreaPlane plane, EdgeNet net, int[] outer, P2 probe)
    {
        Plane = plane;
        Net = net;
        Outer = outer;
        Probe = probe;
        rim = [.. outer.Select(i => plane.To(net.Points[i]))];
        angles = [.. rim.Select((x, i) =>
        {
            var next = rim[(i + 1) % rim.Length] - x;
            var last = rim[(i + rim.Length - 1) % rim.Length] - x;
            double angle = Math.Atan2(next.Cross(last), next.Dot(last));
            return angle <= 0 ? angle + 2 * Math.PI : angle;
        })];
        Size = rim.Select((p, i) => p.Cross(rim[(i + 1) % rim.Length])).Sum() / 2;
        Corners = [.. Enumerable.Range(0, outer.Length).Where(i => angles[i] < Corner)];
    }

    private EdgeNet Net { get; }
    public int Area { get; set; }
    public AreaPlane Plane { get; }
    public int[] Outer { get; }
    /// <summary>A place just inside the region.</summary>
    public P2 Probe { get; }
    public double Size { get; }
    public List<int[]> Inner { get; } = [];
    public List<int> Points { get; } = [];
    private int[] Corners { get; }

    /// <summary>True while the region is filled with a structured grid between four sides.</summary>
    public bool Mapped { get; set; }

    /// <summary>Convex, with nothing inside.</summary>
    public bool Simple => Inner.Count == 0 && Points.Count == 0 && Outer.Distinct().Count() == Outer.Length && angles.All(a => a <= Math.PI + Straight);

    public bool CanMap(double lowest, double shortest) => Simple && Corners.Length == 4 &&
        Corners.All(i => angles[i] * 180 / Math.PI >= lowest && angles[i] * 180 / Math.PI <= 180 - lowest) &&
        Corners.Select((c, n) => (rim[c] - rim[Corners[(n + 1) % 4]]).Length()).Min() >= shortest;

    public double SharpestCorner => Corners.Select(i => Math.Min(angles[i], Math.PI - angles[i]) * 180 / Math.PI).DefaultIfEmpty(0).Min();

    public void AddInner(int[] walk)
    {
        Inner.Add(walk);
        holes.Add([.. walk.Select(i => Plane.To(Net.Points[i]))]);
    }

    public bool Contains(P2 p) => Inside(rim, p) && !holes.Any(h => Inside(h, p));

    /// <summary>The four sides, with the points that neighbours added.</summary>
    public int[][] Sides => [.. Corners.Select((start, n) =>
    {
        int count = (Corners[(n + 1) % Corners.Length] - start + Outer.Length - 1) % Outer.Length + 1;
        return Net.Expand([.. Enumerable.Range(0, count + 1).Select(i => Outer[(start + i) % Outer.Length])]);
    })];

    /// <summary>All lines of the region, each closed.</summary>
    public IEnumerable<int[]> Walks => Inner.Prepend(Outer).Select(w => Net.Expand([.. w, w[0]]));

    public static bool Inside(P2[] shape, P2 p)
    {
        bool inside = false;
        for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
        {
            var a = shape[i];
            var b = shape[j];
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }
}
