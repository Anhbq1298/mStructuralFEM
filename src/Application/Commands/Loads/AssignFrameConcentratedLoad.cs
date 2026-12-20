using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AssignFrameConcentratedLoad(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, LoadDirection Direction = LoadDirection.Gravity, double Value = 0,
    double Position = 0.5, bool Moment = false)
    : ObjectLoadCommand(Members, Mode)
{
    public override string Name => nameof(AssignFrameConcentratedLoad);
    protected override IObjectLoad Make(ObjectId id, ObjectId target) => new FrameConcentratedLoad(id, target, Pattern, Direction, Value, Position, Moment);
    protected override bool Matches(IObjectLoad load) => load is FrameConcentratedLoad x && x.Pattern == Pattern && x.Moment == Moment;
}
