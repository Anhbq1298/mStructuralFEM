using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AssignPointDisplacement(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, V3 Translation = default, V3 Rotation = default)
    : ObjectLoadCommand(Members, Mode)
{
    public override string Name => nameof(AssignPointDisplacement);
    protected override IObjectLoad Make(ObjectId id, ObjectId target) => new PointDisplacement(id, target, Pattern, Translation, Rotation);
    protected override bool Matches(IObjectLoad load) => load is PointDisplacement x && x.Pattern == Pattern;
}
