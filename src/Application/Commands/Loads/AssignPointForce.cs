using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AssignPointForce(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, V3 Force = default, V3 Moment = default)
    : ObjectLoadCommand(Members, Mode)
{
    public override string Name => nameof(AssignPointForce);
    protected override IObjectLoad Make(ObjectId id, ObjectId target) => new PointForce(id, target, Pattern, Force, Moment);
    protected override bool Matches(IObjectLoad load) => load is PointForce x && x.Pattern == Pattern;
}
