using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

// Construct one undoable transaction. Coordinates are global metres on the active story.
public static class PlanDrawing
{
    public static ImmutableArray<IModelCommand> Create(PhysicalModel model, string tool, StoryId story,
        V3 first, V3? second = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var level = model.Definitions.Stories.Single(s => s.Id == story);
        var commands = ImmutableArray.CreateBuilder<IModelCommand>();
        var pending = new List<PointObject>();
        var labels = model.Points.Cast<IStructuralObject>().Concat(model.Frames).Concat(model.Areas)
            .Select(o => o.Label).ToHashSet(StringComparer.Ordinal);
        string Next(string prefix, int count)
        {
            string label;
            do
            {
                label = $"{prefix}{++count}";
            } while (!labels.Add(label));
            return label;
        }
        ObjectId Joint(V3 xy, StoryDefinition at)
        {
            var position = xy with { Z = at.Elevation };
            var existing = model.Points.Concat(pending)
                .Where(p => (p.Position - position).Length() <= 1e-9).Take(2).ToArray();
            if (existing.Length > 1)
            {
                throw new InvalidDataException("Coincident points. Choose endpoints by ID.");
            }
            if (existing.Length == 1)
            {
                if (existing[0].Story != at.Id)
                {
                    throw new InvalidDataException("A point from another story occupies this position. Choose it by ID.");
                }
                return existing[0].Id;
            }
            var point = new PointObject(ObjectId.New(), Next("P", model.Points.Length + pending.Count), at.Id, position);
            pending.Add(point);
            commands.Add(new AddPoint(point));
            return point.Id;
        }
        var i = Joint(first, level);
        if (tool == "Point")
        {
            if (commands.Count == 0) throw new InvalidDataException("A point already exists here.");
            return commands.ToImmutable();
        }
        var upper = model.Definitions.Stories.Where(s => s.Elevation > level.Elevation)
            .MinBy(s => s.Elevation);
        if (tool is "Column" or "Wall" && upper == null)
        {
            throw new InvalidDataException("Choose a level below the roof to draw up one story.");
        }
        var end = second ?? first;
        if (tool != "Column" && first.X == end.X && first.Y == end.Y)
        {
            throw new InvalidDataException("Choose a different end point.");
        }
        if (tool is "Frame" or "Column")
        {
            var top = tool == "Column" ? upper! : level;
            var j = Joint(tool == "Column" ? first : end, top);
            var sections = model.Definitions.FrameSections;
            var section = tool == "Column" ? sections.FirstOrDefault(s => s.Id.Value == "C400x400") : null;
            section ??= sections.FirstOrDefault() ?? throw new InvalidDataException("No frame section.");
            commands.Add(new DrawFrame(new(ObjectId.New(), Next("F", model.Frames.Length), top.Id, i, j, section.Id)));
        }
        else if (tool == "Floor")
        {
            if (end.X == first.X || end.Y == first.Y) throw new InvalidDataException("Pick opposite corners of a rectangle.");
            var section = model.Definitions.ShellSections.FirstOrDefault(s => s is SlabSection)
                ?? throw new InvalidDataException("No slab section.");
            var corners = ImmutableArray.Create(i, Joint(first with { X = end.X }, level), Joint(end, level),
                Joint(first with { Y = end.Y }, level));
            commands.Add(new DrawFloor(AreaObject.Floor(ObjectId.New(), Next("S", model.Areas.Length), story, corners, section.Id)));
        }
        else if (tool == "Wall")
        {
            var section = model.Definitions.ShellSections.OfType<WallSection>().FirstOrDefault()
                ?? throw new InvalidDataException("No wall section.");
            var corners = ImmutableArray.Create(i, Joint(end, level), Joint(end, upper!), Joint(first, upper!));
            commands.Add(new DrawWall(AreaObject.Wall(ObjectId.New(), Next("W", model.Areas.Length), upper!.Id, corners, section.Id)));
        }
        else throw new ArgumentException("Unknown drawing tool.", nameof(tool));
        token.ThrowIfCancellationRequested();
        return commands.ToImmutable();
    }
}
