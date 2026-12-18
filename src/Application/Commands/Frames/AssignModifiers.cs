using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignModifiers(ObjectId Member, FrameFactors Factors) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignModifiers);
    protected override FrameObject Update(FrameObject frame) =>
        frame with { Factors = Factors with { ReleaseI = frame.Factors?.ReleaseI ?? false } };
}
