using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Puts one equal load on each chosen object.</summary>
public abstract record ObjectLoadCommand(ImmutableArray<ObjectId> Members, LoadEditMode Mode) : LoadCommand(Members, Mode)
{
    protected abstract IObjectLoad Make(ObjectId id, ObjectId target);

    private protected sealed override IEnumerable<IObjectLoad> Build(GeometryEdit edit) => Members.Select(target => Make(edit.NextId(), target));
}
