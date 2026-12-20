using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Moves joints together by one distance. Walls and floors that move whole keep their shape on the way.</summary>
public sealed record MovePoints(ImmutableArray<ObjectId> Points, V3 Distance) : GeometryCommand
{
    public override ObjectId Target => Points.IsDefaultOrEmpty ? default : Points[0];
    public override string Name => nameof(MovePoints);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Points.IsDefaultOrEmpty || Points.Distinct().Count() != Points.Length) throw new InvalidDataException("Choose distinct joints to move.");
        if (!double.IsFinite(Distance.Length()) || Distance == default) throw new InvalidDataException("Enter a distance.");
        PointPlacement.Set(edit, Points.ToDictionary(id => id, id => edit.Point(id).Position + Distance));
    }
}
