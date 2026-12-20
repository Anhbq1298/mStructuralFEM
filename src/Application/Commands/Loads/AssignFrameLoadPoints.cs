using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Puts several concentrated loads on each frame as one edit. Replace and Delete act on concentrated loads of this type and pattern.</summary>
public sealed record AssignFrameLoadPoints(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, LoadDirection Direction,
    ImmutableArray<LoadOrdinate> Rows, bool Absolute = false, bool Moment = false)
    : FrameRowsCommand(Members, Pattern, Mode, Direction, Rows, Absolute, Moment)
{
    public override string Name => nameof(AssignFrameLoadPoints);
    private protected override string? RowProblem => Problem(Rows);

    public static string? Problem(ImmutableArray<LoadOrdinate> rows) => rows.IsDefaultOrEmpty ? "Enter a distance and a load." : null;

    private protected override IEnumerable<IObjectLoad> Place(GeometryEdit edit, ObjectId target, ImmutableArray<LoadOrdinate> rows) =>
        rows.Select(r => new FrameConcentratedLoad(edit.NextId(), target, Pattern, Direction, r.Value, r.Distance, Moment));

    protected override bool Matches(IObjectLoad load) => load is FrameConcentratedLoad x && x.Pattern == Pattern && x.Moment == Moment;
}
