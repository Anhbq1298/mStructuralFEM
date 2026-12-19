using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Queries;

/// <summary>Finds where one edit repeats when stories are marked similar.</summary>
public static class SimilarStories
{
    public static ImmutableArray<StoryId> Of(PhysicalModel model, StoryId story)
    {
        var stories = model.Definitions.Stories;
        var own = stories.FirstOrDefault(s => s.Id == story) ?? throw new KeyNotFoundException($"Unknown story {story.Value}.");
        var master = own.IsMaster ? own.Id : own.SimilarTo;
        return master == null ? [story] : [.. stories.Where(s => s.Id == master || s.SimilarTo == master).Select(s => s.Id)];
    }

    /// <summary>The object and those of the same type at the same plan position on similar stories.</summary>
    public static ImmutableArray<ObjectId> Counterparts(PhysicalModel model, ObjectId id)
    {
        var item = model.Objects().FirstOrDefault(o => o.Id == id) ?? throw new KeyNotFoundException("Unknown object.");
        var points = model.Points.ToDictionary(p => p.Id, p => p.Position);
        var elevation = model.Definitions.Stories.ToDictionary(s => s.Id, s => s.Elevation);
        var order = model.Definitions.Stories.OrderBy(s => s.Elevation).Select((s, i) => (s.Elevation, i)).ToArray();
        var level = model.Definitions.Stories.ToDictionary(s => s.Id, s => order.Single(o => o.Elevation == s.Elevation).i);
        // Plan position and the number of stories each joint sits below the top one.
        string Shape(IStructuralObject o)
        {
            IEnumerable<ObjectId> joints = o switch
            {
                FrameObject f => [f.I, f.J],
                AreaObject a => a.Corners,
                _ => [o.Id]
            };
            int Level(double z) => order.FirstOrDefault(x => x.Elevation >= z - 1e-9, (0, order.Length)).i;
            return o.GetType().Name + string.Join(';', joints.Select(j => FormattableString.Invariant(
                $"{Math.Round(points[j].X, 6) + 0.0},{Math.Round(points[j].Y, 6) + 0.0},{level[o.Story] - Level(points[j].Z)}")).Order(StringComparer.Ordinal));
        }
        string shape = Shape(item);
        var stories = Of(model, item.Story);
        return [.. model.Objects().Where(o => stories.Contains(o.Story) && Shape(o) == shape).OrderBy(o => elevation[o.Story]).Select(o => o.Id)];
    }
}
