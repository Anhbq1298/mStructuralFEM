using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignFrameSettings(ObjectId Member, FrameAssignments Settings) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignFrameSettings);
    protected override FrameObject Update(FrameObject frame) => frame with
    {
        Factors = frame.Factors is { } f ? f with { ReleaseI = false } : null,
        Assignments = Settings == new FrameAssignments() ? null : Settings
    };
}
