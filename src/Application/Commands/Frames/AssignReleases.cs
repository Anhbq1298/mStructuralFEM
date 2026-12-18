using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignReleases(ObjectId Member, bool ReleaseI) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignReleases);
    protected override FrameObject Update(FrameObject frame)
    {
        if (frame.Assignments is not { } settings)
        {
            return frame with { Factors = (frame.Factors ?? new FrameFactors()) with { ReleaseI = ReleaseI } };
        }
        double? stiffness = ReleaseI ? 0 : null;
        var end = settings.Releases.I with { M2 = stiffness, M3 = stiffness };
        return frame with { Assignments = settings with { Releases = settings.Releases with { I = end } } };
    }
}
