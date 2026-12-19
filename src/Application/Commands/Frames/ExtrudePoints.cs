using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Draws a frame from each joint along a vector.</summary>
public sealed record ExtrudePoints(ImmutableArray<ObjectId> Points, V3 Along, FrameSectionId Section) : GeometryCommand
{
    public override ObjectId Target => Points.IsDefaultOrEmpty ? default : Points[0];
    public override string Name => nameof(ExtrudePoints);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Points.IsDefaultOrEmpty) throw new InvalidDataException("Choose the points to extrude.");
        string prefix = Conventions.IsVertical(Along.Unit()) ? "C" : Math.Abs(Along.Unit().Z) <= Conventions.HorizontalSineTolerance ? "B" : "D";
        int before = edit.Model.Frames.Length;
        foreach (var id in Points)
        {
            var start = edit.Point(id);
            var end = edit.Point(edit.Joint(start.Position + Along));
            if (edit.Model.Frames.Any(f => f.I == id && f.J == end.Id || f.I == end.Id && f.J == id)) continue;
            // Ends run upward so that the same rule sets the local axes of every column.
            var (i, j) = end.Position.Z < start.Position.Z ? (end, start) : (start, end);
            edit.Model = edit.Model with
            {
                Frames = edit.Model.Frames.Add(new(edit.NextId(), edit.NextLabel(prefix, j.Story), j.Story, i.Id, j.Id, Section))
            };
        }
        if (edit.Model.Frames.Length == before) throw new InvalidDataException("Frames already exist there.");
    }
}
