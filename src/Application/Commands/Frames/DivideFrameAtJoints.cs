using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Cuts a frame at the joints that lie on it and, if asked, where other frames cross it.</summary>
public sealed record DivideFrameAtJoints(ObjectId Member, bool AtCrossings = false) : GeometryCommand
{
    private const double OnLine = 1e-6;

    public override ObjectId Target => Member;
    public override string Name => nameof(DivideFrameAtJoints);

    private protected override void Edit(GeometryEdit edit)
    {
        var frame = Find(edit.Model.Frames);
        var start = edit.Point(frame.I).Position;
        var span = edit.Point(frame.J).Position - start;
        double length = span.Length();
        var axis = span.Unit();
        var cuts = new List<double>();
        foreach (var point in edit.Model.Points)
        {
            double s = (point.Position - start).Dot(axis);
            if (s <= OnLine || s >= length - OnLine) continue;
            double offset = (point.Position - (start + axis * s)).Length();
            if (offset <= GeometryEdit.Tolerance) cuts.Add(s);
            else if (offset <= OnLine) throw new InvalidDataException($"Point {point.Label} lies {offset:G2} m off the frame. Align it first.");
        }
        if (AtCrossings)
        {
            var points = edit.Model.Points.ToDictionary(p => p.Id, p => p.Position);
            foreach (var other in edit.Model.Frames.Where(f => f.Id != Member))
            {
                if (LineCrossing.Find(start, start + span, points[other.I], points[other.J]) is { } hit &&
                    hit.S is > 0 and < 1 && hit.T is >= 0 and <= 1)
                {
                    cuts.Add(hit.S * length);
                }
            }
        }
        FrameSplitter.Split(edit, frame, cuts);
    }
}
