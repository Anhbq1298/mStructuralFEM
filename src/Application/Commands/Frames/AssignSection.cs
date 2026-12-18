using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignSection(ObjectId Member, FrameSectionId Section) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignSection);
    protected override FrameObject Update(FrameObject frame) => frame with { Section = Section };
}
