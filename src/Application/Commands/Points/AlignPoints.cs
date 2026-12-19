using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Projects joints in plan onto the line through two positions. Elevations do not change.</summary>
public sealed record AlignPoints(ImmutableArray<ObjectId> Points, V3 From, V3 To) : GeometryCommand
{
    public override ObjectId Target => Points.IsDefaultOrEmpty ? default : Points[0];
    public override string Name => nameof(AlignPoints);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Points.IsDefaultOrEmpty) throw new InvalidDataException("Choose the points to align.");
        var along = ((To - From) with { Z = 0 }).Unit();
        foreach (var id in Points)
        {
            var point = edit.Point(id);
            var foot = From + along * (point.Position - From).Dot(along);
            edit.Model = edit.Model with
            {
                Points = edit.Model.Points.Replace(point, point with { Position = foot with { Z = point.Position.Z } })
            };
        }
        edit.RejectCoincident(Points);
    }
}
