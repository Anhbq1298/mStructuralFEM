using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Swaps the ends. End conditions, section rotation and insertion point follow, so nothing moves in space.</summary>
public sealed record ReverseFrame(ObjectId Member) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(ReverseFrame);

    private protected override void Edit(GeometryEdit edit)
    {
        var frame = Find(edit.Model.Frames);
        LoadCarry.Reverse(edit, Member);
        edit.Model = edit.Model with { Frames = edit.Model.Frames.Replace(frame, Turn(frame)) };
    }

    private static FrameObject Turn(FrameObject frame)
    {
        var factors = frame.Factors is { } f ? f with { Angle = f.Angle == 0 ? 0 : -f.Angle, ReleaseI = false } : null;
        var settings = frame.Assignments;
        if (frame.Factors?.ReleaseI == true)
        {
            settings = new(new(J: EndReleases.PinnedI.I));
        }
        else if (settings != null)
        {
            settings = settings with
            {
                Releases = new(settings.Releases.J, settings.Releases.I),
                Offsets = settings.Offsets with { I = settings.Offsets.J, J = settings.Offsets.I },
                // Local axis 3 flips, so left and right swap.
                CardinalPoint = InsertionPoint.Mirror(settings.CardinalPoint)
            };
        }
        return frame with { I = frame.J, J = frame.I, Factors = factors, Assignments = settings };
    }
}
