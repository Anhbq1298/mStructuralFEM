using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Moves one end along the frame axis. A positive distance extends and a negative one trims.</summary>
public sealed record ExtendFrame(ObjectId Member, bool EndJ, double Distance) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(ExtendFrame);

    private protected override void Edit(GeometryEdit edit)
    {
        var frame = Find(edit.Model.Frames);
        var (near, far) = EndJ ? (frame.J, frame.I) : (frame.I, frame.J);
        var span = edit.Point(near).Position - edit.Point(far).Position;
        if (!double.IsFinite(Distance) || Math.Abs(Distance) <= GeometryEdit.Tolerance || span.Length() + Distance <= GeometryEdit.Tolerance)
        {
            throw new InvalidDataException("Use a nonzero distance that leaves a positive length.");
        }
        FrameEnd.Move(edit, frame, EndJ, edit.Point(near).Position + span.Unit() * Distance);
    }
}
