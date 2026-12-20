using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Sets the one load set of each area. Null removes it. Direct loads stay.</summary>
public sealed record AssignAreaLoadSet(ImmutableArray<ObjectId> Members, string? LoadSet)
    : ObjectLoadCommand(Members, LoadSet == null ? LoadEditMode.Delete : LoadEditMode.Replace)
{
    public override string Name => nameof(AssignAreaLoadSet);
    protected override IObjectLoad Make(ObjectId id, ObjectId target) => new AreaLoadSet(id, target, LoadSet!);
    protected override bool Matches(IObjectLoad load) => load is AreaLoadSet;
}
