using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

internal static class FrameEnd
{
    public static void Move(GeometryEdit edit, FrameObject frame, bool endJ, V3 position)
    {
        var old = endJ ? frame.J : frame.I;
        var joint = edit.Joint(position, frame.I, frame.J);
        var moved = endJ ? frame with { J = joint } : frame with { I = joint };
        if (edit.Model.Frames.Any(f => f.Id != frame.Id && (f.I == moved.I && f.J == moved.J || f.I == moved.J && f.J == moved.I)))
        {
            throw new InvalidDataException("Another frame already connects those joints.");
        }
        edit.Model = edit.Model with { Frames = edit.Model.Frames.Replace(frame, moved) };
        edit.DropUnused(old);
    }
}
