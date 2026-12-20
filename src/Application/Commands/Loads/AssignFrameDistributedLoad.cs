using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AssignFrameDistributedLoad(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, LoadDirection Direction = LoadDirection.Gravity, double Start = 0,
    double End = 0, double From = 0, double To = 1, bool Moment = false)
    : ObjectLoadCommand(Members, Mode)
{
    public override string Name => nameof(AssignFrameDistributedLoad);
    protected override IObjectLoad Make(ObjectId id, ObjectId target) => new FrameDistributedLoad(id, target, Pattern, Direction, Start, End, From, To, Moment);
    protected override bool Matches(IObjectLoad load) => load is FrameDistributedLoad x && x.Pattern == Pattern && x.Moment == Moment;
}
