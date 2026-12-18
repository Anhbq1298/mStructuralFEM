using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public sealed class PointObjects(Session session) : ObjectService<PointObject>(session)
{
    protected override ImmutableArray<PointObject> Items(PhysicalModel model) => model.Points;

    public void SetPosition(ObjectId id, V3 position, CancellationToken token = default) =>
        Apply(new MovePoint(id, position), token);
}
