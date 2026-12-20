using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Number of elements along each piece, chosen so that every region can be filled with quads.</summary>
internal sealed class EdgeCounts
{
    private readonly EdgeNet net;
    private readonly double size;
    private readonly SortedDictionary<(int, int), int> counts = [];
    private readonly Dictionary<MeshRegion, int[][]> lines;

    public EdgeCounts(EdgeNet net, IReadOnlyList<MeshRegion> regions, double size, CancellationToken token)
    {
        this.net = net;
        this.size = size;
        lines = regions.ToDictionary(r => r, r => r.Mapped ? r.Sides : [.. r.Walks]);
        while (!Balance(regions, token)) { }
    }

    /// <summary>Elements along a piece. Frames away from shells stay whole.</summary>
    public int this[int a, int b] => counts.GetValueOrDefault(EdgeNet.Key(a, b), 1);

    private double Length(int a, int b) => (net.Points[b] - net.Points[a]).Length();

    private int Sum(int[] side) => Enumerable.Range(1, side.Length - 1).Sum(i => this[side[i - 1], side[i]]);

    private static IEnumerable<(int, int)> Pieces(int[] line) => Enumerable.Range(1, line.Length - 1).Select(i => EdgeNet.Key(line[i - 1], line[i]));

    // False when some regions had to change to the general mesh, so the counts must start again.
    private bool Balance(IReadOnlyList<MeshRegion> regions, CancellationToken token)
    {
        counts.Clear();
        foreach (var key in regions.SelectMany(r => lines[r]).SelectMany(Pieces))
        {
            counts[key] = Math.Max(1, (int)Math.Ceiling(Length(key.Item1, key.Item2) / size - 1e-9));
        }
        long limit = 2 * counts.Values.Sum(c => (long)c) + 200;
        for (int round = 0; ; round++)
        {
            token.ThrowIfCancellationRequested();
            var open = regions.Where(Adjust).ToArray();
            if (open.Length == 0) break;
            if (round < 300 && counts.Values.Sum(c => (long)c) <= limit) continue;
            var stuck = open.Where(r => r.Mapped).ToArray();
            return stuck.Length == 0 ? throw new InvalidDataException("MS1205 The edge counts do not settle. Change the element size.") : !Release(stuck);
        }
        // Lines that meet opposite sides at different places can skew a grid.
        return !Release([.. regions.Where(r => r.Mapped && Skewed(r))]);
    }

    private bool Release(IReadOnlyList<MeshRegion> regions)
    {
        foreach (var region in regions)
        {
            region.Mapped = false;
            lines[region] = [.. region.Walks];
        }
        return regions.Count > 0;
    }

    private bool Skewed(MeshRegion region)
    {
        double allowed = Math.Min(45, region.SharpestCorner - 5);
        var sides = lines[region].Select(side => Enumerable.Range(1, side.Length - 1).SelectMany(i =>
        {
            int n = this[side[i - 1], side[i]];
            var (a, b) = (region.Plane.To(net.Points[side[i - 1]]), region.Plane.To(net.Points[side[i]]));
            return Enumerable.Range(0, n).Select(k => a + (b - a) * ((double)k / n));
        }).Append(region.Plane.To(net.Points[side[^1]])).ToArray()).ToArray();
        var grid = QuadGrid.Between(sides[0], sides[1], [.. sides[2].Reverse()], [.. sides[3].Reverse()]);
        for (int i = 1; i < grid.GetLength(0); i++)
        for (int j = 1; j < grid.GetLength(1); j++)
        {
            var quality = QuadQuality.Of(grid[i - 1, j - 1], grid[i, j - 1], grid[i, j], grid[i - 1, j]);
            if (quality.MinimumAngle < allowed || quality.MaximumAngle > 180 - allowed) return true;
        }
        return false;
    }

    private bool Adjust(MeshRegion region)
    {
        bool changed = false;
        if (!region.Mapped)
        {
            // Triangles are split in three quads at the middle of their sides, so each line needs an even count.
            foreach (var key in lines[region].SelectMany(Pieces))
            {
                if (counts[key] % 2 == 0) continue;
                counts[key]++;
                changed = true;
            }
            return changed;
        }
        for (int first = 0; first < 2; first++)
        {
            int[] a = lines[region][first], b = lines[region][first + 2];
            for (int missing = Sum(a) - Sum(b); missing != 0; missing -= Math.Sign(missing))
            {
                var key = Pieces(missing > 0 ? b : a).MaxBy(k => Math.Round(Length(k.Item1, k.Item2) / counts[k], 9));
                counts[key]++;
                changed = true;
            }
        }
        return changed;
    }
}
