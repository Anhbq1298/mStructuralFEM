using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Sweeps frames along a vector into walls (vertical) or floors (horizontal).</summary>
public sealed record ExtrudeFrames(ImmutableArray<ObjectId> Frames, V3 Along, ShellSectionId Section) : GeometryCommand
{
    public override ObjectId Target => Frames.IsDefaultOrEmpty ? default : Frames[0];
    public override string Name => nameof(ExtrudeFrames);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Frames.IsDefaultOrEmpty) throw new InvalidDataException("Choose the frames to extrude.");
        bool wall = Conventions.IsVertical(Along.Unit());
        var elevation = edit.Model.Definitions.Stories.ToDictionary(s => s.Id, s => s.Elevation);
        int before = edit.Model.Areas.Length;
        foreach (var id in Frames)
        {
            var frame = edit.Model.Frames.FirstOrDefault(f => f.Id == id) ?? throw new InvalidDataException("Choose frames only.");
            var (i, j) = (edit.Point(frame.I), edit.Point(frame.J));
            var far = edit.Joint(j.Position + Along);
            var near = edit.Joint(i.Position + Along);
            bool turn = wall ? Along.Z < 0 : (j.Position - i.Position).Cross(Along).Z < 0;
            ImmutableArray<ObjectId> corners = turn ? [near, far, j.Id, i.Id] : [i.Id, j.Id, far, near];
            if (edit.Model.Areas.Any(a => a.Corners.ToHashSet().SetEquals(corners))) continue;
            var story = corners.Select(c => edit.Point(c).Story).MaxBy(s => elevation[s]);
            edit.Model = edit.Model with
            {
                Areas = edit.Model.Areas.Add(new(edit.NextId(), edit.NextLabel(wall ? "W" : "F", story), story, corners, Section,
                    wall ? AreaRole.Wall : AreaRole.Floor))
            };
        }
        if (edit.Model.Areas.Length == before) throw new InvalidDataException("Areas already exist there.");
    }
}
