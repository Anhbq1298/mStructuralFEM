using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Queries;

public static class ObjectStack
{
    /// <summary>The object and those directly below it: columns end to end, or areas with the same plan outline.</summary>
    public static ImmutableArray<ObjectId> Below(PhysicalModel model, ObjectId id)
    {
        var points = model.Points.ToDictionary(p => p.Id);
        var result = ImmutableArray.CreateBuilder<ObjectId>();
        if (model.Frames.FirstOrDefault(f => f.Id == id) is { } frame)
        {
            ObjectId Low(FrameObject f) => points[f.I].Position.Z <= points[f.J].Position.Z ? f.I : f.J;
            for (var at = frame; at != null && !result.Contains(at.Id);)
            {
                result.Add(at.Id);
                if (!Vertical(at, points)) break;
                var low = Low(at);
                at = model.Frames.FirstOrDefault(f => (f.I == low || f.J == low) && Low(f) != low && Vertical(f, points));
            }
            return result.ToImmutable();
        }
        var area = model.Areas.FirstOrDefault(a => a.Id == id) ?? throw new KeyNotFoundException("Choose a frame or an area.");
        double Top(AreaObject a) => a.Corners.Max(c => points[c].Position.Z);
        bool SamePlan(AreaObject a) => a.Corners.Length == area.Corners.Length && a.Role == area.Role &&
            a.Corners.All(c => area.Corners.Any(o => Math.Abs(points[o].Position.X - points[c].Position.X) <= 1e-9 &&
                Math.Abs(points[o].Position.Y - points[c].Position.Y) <= 1e-9));
        return [.. model.Areas.Where(a => Top(a) <= Top(area) && SamePlan(a)).OrderByDescending(Top).Select(a => a.Id)];
    }

    private static bool Vertical(FrameObject f, Dictionary<ObjectId, PointObject> points) =>
        Conventions.IsVertical((points[f.J].Position - points[f.I].Position).Unit());
}
