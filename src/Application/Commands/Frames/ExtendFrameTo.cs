using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Extends or trims one end to the line of another frame.</summary>
public sealed record ExtendFrameTo(ObjectId Member, bool EndJ, ObjectId Other) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(ExtendFrameTo);

    private protected override void Edit(GeometryEdit edit)
    {
        var frame = Find(edit.Model.Frames);
        var other = edit.Model.Frames.FirstOrDefault(f => f.Id == Other) ?? throw new InvalidDataException("Choose a target frame.");
        var start = edit.Point(frame.I).Position;
        var end = edit.Point(frame.J).Position;
        if (LineCrossing.Find(start, end, edit.Point(other.I).Position, edit.Point(other.J).Position) is not { } hit)
        {
            throw new InvalidDataException("The two lines do not meet.");
        }
        double length = (end - start).Length();
        double remaining = (EndJ ? hit.S : 1 - hit.S) * length;
        if (remaining <= GeometryEdit.Tolerance || Math.Abs(remaining - length) <= GeometryEdit.Tolerance)
        {
            throw new InvalidDataException("The frame already ends there, or would have no length.");
        }
        FrameEnd.Move(edit, frame, EndJ, start + (end - start) * hit.S);
    }
}
