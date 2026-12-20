using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Copies objects. A copy that would land on an object of the same type is dropped and the existing one stays.
/// Joints chosen by ID bring their assignments. Joints created only to hold a copied member start free.</summary>
public abstract record ReplicateCommand(ImmutableArray<ObjectId> Members, bool WithAssignments) : GeometryCommand
{
    public override ObjectId Target => Members.IsDefaultOrEmpty ? default : Members[0];

    private protected abstract IReadOnlyList<CopyTransform> Copies(PhysicalModel model);

    /// <summary>Copies left out because an object of the same type was already there.</summary>
    public int Skipped(PhysicalModel before, PhysicalModel after) => Make(before).Skipped;

    private protected sealed override void Edit(GeometryEdit edit)
    {
        var (model, added, _) = Make(edit.Model);
        if (added == 0) throw new InvalidDataException("Every copy lands on an existing object.");
        edit.Model = model;
    }

    private (PhysicalModel Model, int Added, int Skipped) Make(PhysicalModel source)
    {
        if (Members.IsDefaultOrEmpty || Members.Distinct().Count() != Members.Length) throw new InvalidDataException("Choose distinct objects.");
        var edit = new GeometryEdit(source, Target);
        var objects = source.Objects().ToDictionary(o => o.Id);
        var chosen = Members.Select(id => objects.GetValueOrDefault(id) ?? throw new InvalidDataException("Missing object.")).ToArray();
        var points = source.Points.ToDictionary(p => p.Id);
        var elevation = source.Definitions.Stories.ToDictionary(s => s.Id, s => s.Elevation);
        int added = 0;
        int skipped = 0;
        foreach (var copy in Copies(source))
        {
            ObjectId Joint(ObjectId id)
            {
                int count = edit.Model.Points.Length;
                var joint = edit.Joint(copy.Map(points[id].Position));
                if (edit.Model.Points.Length > count && WithAssignments && points[id].Diaphragm is { } diaphragm)
                {
                    var point = edit.Point(joint);
                    edit.Model = edit.Model with { Points = edit.Model.Points.Replace(point, point with { Diaphragm = diaphragm }) };
                }
                return joint;
            }
            StoryId Story(params IEnumerable<ObjectId> joints) => joints.Select(id => edit.Point(id).Story).MaxBy(s => elevation[s]);
            string Label(IStructuralObject item, string prefix, StoryId story) =>
                story != item.Story && edit.TakeLabel(item.Label, story) ? item.Label : edit.NextLabel(prefix, story);
            foreach (var item in chosen.OrderBy(o => o is PointObject ? 0 : 1))
            {
                if (item is PointObject p)
                {
                    int count = edit.Model.Points.Length;
                    var joint = edit.Joint(copy.Map(p.Position));
                    if (edit.Model.Points.Length == count)
                    {
                        skipped++;
                        continue;
                    }
                    if (WithAssignments)
                    {
                        var made = edit.Point(joint);
                        var kept = copy.Orient(p) with { Id = joint, Label = made.Label, Story = made.Story, Position = made.Position, SourceLine = 0, Metadata = null };
                        edit.Model = edit.Model with { Points = edit.Model.Points.Replace(made, kept) };
                        LoadCarry.Copy(edit, p.Id, joint, copy, false);
                    }
                    added++;
                }
                else if (item is FrameObject f)
                {
                    var (i, j) = (Joint(f.I), Joint(f.J));
                    if (edit.Model.Frames.Any(x => x.I == i && x.J == j || x.I == j && x.J == i))
                    {
                        skipped++;
                        continue;
                    }
                    var story = Story(i, j);
                    var role = f.Role(points);
                    var made = f with
                    {
                        Id = edit.NextId(), Label = Label(f, role == FrameRole.Column ? "C" : role == FrameRole.Beam ? "B" : "D", story),
                        Story = story, I = i, J = j, SourceLine = 0, Metadata = null
                    };
                    if (!WithAssignments)
                    {
                        double angle = f.Factors?.Angle ?? 0;
                        made = made with { Assignments = null, Factors = angle == 0 ? null : new(Angle: angle), MassModifier = null, WeightModifier = null, Groups = [] };
                    }
                    made = copy.Orient(made, points[f.J].Position - points[f.I].Position);
                    edit.Model = edit.Model with { Frames = edit.Model.Frames.Add(made) };
                    if (WithAssignments) LoadCarry.Copy(edit, f.Id, made.Id, copy, false);
                    added++;
                }
                else if (item is AreaObject a)
                {
                    ImmutableArray<ObjectId> corners = [.. a.Corners.Select(Joint)];
                    if (edit.Model.Areas.Any(x => x.Corners.Length == corners.Length && x.Corners.ToHashSet().SetEquals(corners)))
                    {
                        skipped++;
                        continue;
                    }
                    // A mirror turns the outline over, so run it the other way round from the same corner.
                    if (copy.Mirror) corners = [corners[0], .. corners.Skip(1).Reverse()];
                    var story = Story(corners);
                    var made = a with
                    {
                        Id = edit.NextId(), Label = Label(a, a.IsWall ? "W" : a.Role == AreaRole.Floor ? "F" : "O", story),
                        Story = story, Corners = corners, SourceLine = 0, Metadata = null
                    };
                    if (!WithAssignments)
                    {
                        made = made with { Modifiers = ShellModifiers.One, LocalAxisDegrees = null, Diaphragm = null, Pier = null, Spandrel = null, Groups = [] };
                    }
                    edit.Model = edit.Model with { Areas = edit.Model.Areas.Add(copy.Orient(made)) };
                    if (WithAssignments) LoadCarry.Copy(edit, a.Id, made.Id, copy, !a.IsWall);
                    added++;
                }
            }
        }
        return (edit.Model, added, skipped);
    }
}
