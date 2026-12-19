using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Cuts an area with the line through two positions in its plane.</summary>
public sealed record SplitArea(ObjectId Member, V3 From, V3 To) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(SplitArea);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        var corners = area.Corners.Select(edit.Point).ToArray();
        var normal = AreaOutline.Normal([.. corners.Select(c => c.Position)]).Unit();
        if (Math.Abs((From - corners[0].Position).Dot(normal)) > 1e-6 || Math.Abs((To - corners[0].Position).Dot(normal)) > 1e-6)
        {
            throw new InvalidDataException("The cutting line must lie in the plane of the area.");
        }
        var across = normal.Cross((To - From).Unit());
        double Side(ObjectId id) => (edit.Point(id).Position - From).Dot(across);
        double Along(ObjectId id) => (edit.Point(id).Position - From).Dot((To - From).Unit());

        // Every place where the outline meets the line becomes a corner first.
        var loop = new List<ObjectId>();
        for (int i = 0; i < corners.Length; i++)
        {
            var (a, b) = (corners[i], corners[(i + 1) % corners.Length]);
            loop.Add(a.Id);
            double da = Side(a.Id);
            double db = Side(b.Id);
            if (da > GeometryEdit.Tolerance && db < -GeometryEdit.Tolerance || da < -GeometryEdit.Tolerance && db > GeometryEdit.Tolerance)
            {
                loop.Add(edit.Joint(a.Position + (b.Position - a.Position) * (da / (da - db)), a.Id, b.Id));
            }
        }
        var parts = new List<ImmutableArray<ObjectId>>();
        var open = new Stack<List<ObjectId>>([loop]);
        while (open.TryPop(out var part))
        {
            if (Chord(part) is not { } cut)
            {
                parts.Add([.. part]);
                continue;
            }
            open.Push([.. part[..(cut.First + 1)], .. part[cut.Second..]]);
            open.Push(part[cut.First..(cut.Second + 1)]);
        }
        if (parts.Count < 2) throw new InvalidDataException("The line does not cut this area.");
        AreaSplitter.Replace(edit, area, parts);

        // Two neighbouring corners on the line with the area between them.
        (int First, int Second)? Chord(List<ObjectId> part)
        {
            var on = Enumerable.Range(0, part.Count).Where(i => Math.Abs(Side(part[i])) <= GeometryEdit.Tolerance).OrderBy(i => Along(part[i])).ToArray();
            for (int n = 1; n < on.Length; n++)
            {
                int a = Math.Min(on[n - 1], on[n]);
                int b = Math.Max(on[n - 1], on[n]);
                if (b - a is 1 || b - a == part.Count - 1) continue;
                var middle = (edit.Point(part[a]).Position + edit.Point(part[b]).Position) * 0.5;
                if (Inside(part, middle)) return (a, b);
            }
            return null;
        }

        // Counts the edges that a ray along the normal of the line meets.
        bool Inside(List<ObjectId> part, V3 p)
        {
            double place = (p - From).Dot((To - From).Unit());
            bool inside = false;
            for (int i = 0; i < part.Count; i++)
            {
                var (a, b) = (part[i], part[(i + 1) % part.Count]);
                double x = Along(a);
                double y = Along(b);
                if (x > place == y > place) continue;
                if (Side(a) + (Side(b) - Side(a)) * (place - x) / (y - x) > 0) inside = !inside;
            }
            return inside;
        }
    }
}
