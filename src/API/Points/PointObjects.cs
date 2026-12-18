using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public sealed class PointObjects(Session session) : ObjectService<PointObject>(session)
{
    protected override ImmutableArray<PointObject> Items(PhysicalModel model) => model.Points;

    public PointAssignments GetAssignments(ObjectId id) => Get(id).Assignments;

    public V3 GetCoordCartesian(ObjectId id) => Get(id).Position;

    public (double R, double? Theta, double Z) GetCoordCylindrical(ObjectId id)
    {
        var position = GetCoordCartesian(id);
        var polar = PointCoordinates.From(position);
        return (polar.RadiusXY, polar.AzimuthDegrees, position.Z);
    }

    public (double R, double? A, double? B) GetCoordSpherical(ObjectId id)
    {
        var polar = PointCoordinates.From(GetCoordCartesian(id));
        return (polar.RadiusXYZ, polar.AzimuthDegrees, polar.PolarDegrees);
    }

    public ImmutableArray<bool> GetRestraint(ObjectId id) => GetAssignments(id).Restraints.Components();

    public string? GetDiaphragm(ObjectId id) => GetAssignments(id).Diaphragm;

    public ImmutableArray<PointConnection> GetConnectivity(ObjectId id, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var model = Snapshot;
        if (!model.Points.Any(point => point.Id == id))
        {
            throw new KeyNotFoundException($"Unknown point ID {id}.");
        }
        return PointConnectivity.Enumerate(model, token).Where(entry => entry.Point == id)
            .Select(entry => entry.Connection).ToImmutableArray();
    }

    public void SetPosition(ObjectId id, V3 position, CancellationToken token = default) =>
        Apply(new MovePoint(id, position), token);
}
