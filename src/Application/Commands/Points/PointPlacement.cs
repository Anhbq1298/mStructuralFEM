using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

internal static class PointPlacement
{
    /// <summary>Puts joints at new places. A joint that changes elevation moves to the story at or above it, and takes a free label there if needed.</summary>
    public static void Set(GeometryEdit edit, IReadOnlyDictionary<ObjectId, V3> places)
    {
        var levels = edit.Model.Definitions.Stories.OrderBy(s => s.Elevation).ToArray();
        var changed = new List<PointObject>();
        foreach (var point in edit.Model.Points)
        {
            if (!places.TryGetValue(point.Id, out var place))
            {
                changed.Add(point);
                continue;
            }
            var next = point with { Position = place };
            if (Math.Abs(place.Z - point.Position.Z) > GeometryEdit.Tolerance)
            {
                var story = levels.FirstOrDefault(s => s.Elevation >= place.Z - GeometryEdit.Tolerance)
                    ?? throw new InvalidDataException($"Joint {point.Label} would lie above the top story.");
                if (story.Id != point.Story)
                {
                    next = next with { Story = story.Id, Label = edit.TakeLabel(point.Label, story.Id) ? point.Label : edit.NextLabel("", story.Id) };
                }
            }
            changed.Add(next);
        }
        edit.Model = edit.Model with { Points = [.. changed] };
        edit.RejectCoincident(places.Keys);
    }
}
