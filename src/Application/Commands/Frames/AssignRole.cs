using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignRole(ObjectId Member, FrameRole? Role) : FrameAssignment(Member)
{
    public override string Name => nameof(AssignRole);
    protected override FrameObject Update(FrameObject frame) => frame with { RoleOverride = Role };
}
