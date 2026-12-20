using Structural.Core.Domain;

namespace Structural.Analysis.Meshing;

/// <summary>Mean plane of an area, its outline and its openings.</summary>
internal sealed class AreaPlane
{
    private readonly V3 origin;
    private readonly V3 along;
    private readonly V3 across;
    private readonly V3 normal;
    private readonly P2[] outline;
    private readonly List<P2[]> openings = [];

    public AreaPlane(IReadOnlyList<V3> corners)
    {
        var sum = default(V3);
        for (int i = 0; i < corners.Count; i++)
        {
            sum += (corners[i] - corners[0]).Cross(corners[(i + 1) % corners.Count] - corners[0]);
            origin += corners[i] * (1d / corners.Count);
        }
        normal = sum.Unit();
        // The longest edge gives the main direction.
        var edge = Enumerable.Range(0, corners.Count).Select(i => corners[(i + 1) % corners.Count] - corners[i]).MaxBy(e => Math.Round(e.Length(), 6));
        along = (edge - normal * edge.Dot(normal)).Unit();
        across = normal.Cross(along);
        outline = [.. corners.Select(To)];
        Warp = corners.Max(c => Math.Abs(Height(c)));
    }

    /// <summary>Largest distance of a corner from the plane.</summary>
    public double Warp { get; }
    public double Area => outline.Select((p, i) => p.Cross(outline[(i + 1) % outline.Length])).Sum() / 2 - openings.Sum(o => Math.Abs(o.Select((p, i) => p.Cross(o[(i + 1) % o.Length])).Sum() / 2));

    /// <summary>Centre of the area without its openings.</summary>
    public V3 Centre
    {
        get
        {
            double size = 0, x = 0, y = 0;
            void Add(P2[] shape, bool hole)
            {
                double turn = hole && shape.Select((p, i) => p.Cross(shape[(i + 1) % shape.Length])).Sum() > 0 ? -1 : 1;
                for (int i = 0; i < shape.Length; i++)
                {
                    var (p, q) = (shape[i], shape[(i + 1) % shape.Length]);
                    double part = turn * p.Cross(q) / 2;
                    size += part;
                    x += part * (p.X + q.X) / 3;
                    y += part * (p.Y + q.Y) / 3;
                }
            }
            Add(outline, false);
            foreach (var opening in openings) Add(opening, true);
            return From(new(x / size, y / size));
        }
    }

    public P2 To(V3 p) => new((p - origin).Dot(along), (p - origin).Dot(across));
    public double Height(V3 p) => (p - origin).Dot(normal);
    public V3 From(P2 p, double height = 0) => origin + along * p.X + across * p.Y + normal * height;

    public bool Contains(IReadOnlyList<V3> corners) =>
        corners.All(c => Math.Abs(Height(c)) <= EdgeNet.Tolerance + Warp) && corners.All(c => Inside(outline, To(c)) || On(outline, To(c)));

    public void Open(IReadOnlyList<V3> corners) => openings.Add([.. corners.Select(To)]);

    /// <summary>True for a point of the area or its edges, and not inside an opening.</summary>
    public bool Holds(P2 p) => (Inside(outline, p) || On(outline, p)) && !InOpening(p);

    public bool InOutline(P2 p) => Inside(outline, p) || On(outline, p);

    public bool InOpening(P2 p) => openings.Any(o => Inside(o, p) && !On(o, p));

    private static bool On(P2[] shape, P2 p) =>
        shape.Where((a, i) => p.DistanceToSegment(a, shape[(i + 1) % shape.Length]) <= EdgeNet.Tolerance).Any();

    private static bool Inside(P2[] shape, P2 p)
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
