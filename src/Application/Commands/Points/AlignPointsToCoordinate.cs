using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AlignPointsToCoordinate(ImmutableArray<ObjectId> Points, GridAxis Axis, double Value) : GeometryCommand
{
    public override ObjectId Target => Points.IsDefaultOrEmpty ? default : Points[0];
    public override string Name => nameof(AlignPointsToCoordinate);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Points.IsDefaultOrEmpty) throw new InvalidDataException("Choose the points to align.");
        foreach (var id in Points)
        {
            var point = edit.Point(id);
            var position = Axis == GridAxis.X ? point.Position with { X = Value } : point.Position with { Y = Value };
            edit.Model = edit.Model with { Points = edit.Model.Points.Replace(point, point with { Position = position }) };
        }
        edit.RejectCoincident(Points);
    }
}
