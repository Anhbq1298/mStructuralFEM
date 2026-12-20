using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Sets global coordinates of joints in m. A missing value keeps the own coordinate of each joint.</summary>
public sealed record SetCoordinates(ImmutableArray<ObjectId> Points, double? X, double? Y, double? Z) : GeometryCommand
{
    public override ObjectId Target => Points.IsDefaultOrEmpty ? default : Points[0];
    public override string Name => nameof(SetCoordinates);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Points.IsDefaultOrEmpty || Points.Distinct().Count() != Points.Length) throw new InvalidDataException("Choose distinct joints.");
        if (X == null && Y == null && Z == null || new[] { X, Y, Z }.Any(v => v is double n && !double.IsFinite(n)))
        {
            throw new InvalidDataException("Enter a coordinate.");
        }
        PointPlacement.Set(edit, Points.ToDictionary(id => id, id =>
        {
            var own = edit.Point(id).Position;
            return new V3(X ?? own.X, Y ?? own.Y, Z ?? own.Z);
        }));
    }
}
