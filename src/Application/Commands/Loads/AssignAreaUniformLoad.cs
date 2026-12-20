using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AssignAreaUniformLoad(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, LoadDirection Direction = LoadDirection.Gravity, double Value = 0)
    : ObjectLoadCommand(Members, Mode)
{
    public override string Name => nameof(AssignAreaUniformLoad);
    protected override IObjectLoad Make(ObjectId id, ObjectId target) => new AreaUniformLoad(id, target, Pattern, Direction, Value);
    protected override bool Matches(IObjectLoad load) => load is AreaUniformLoad x && x.Pattern == Pattern;
}
