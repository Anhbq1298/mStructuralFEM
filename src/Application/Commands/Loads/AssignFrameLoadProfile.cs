using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Puts a uniform load and straight lines between the rows on each frame as one edit. Both parts act together.
/// Replace and Delete act on distributed loads of this type and pattern.</summary>
public sealed record AssignFrameLoadProfile(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, LoadDirection Direction,
    double Uniform, ImmutableArray<LoadOrdinate> Rows, bool Absolute = false, bool Moment = false)
    : FrameRowsCommand(Members, Pattern, Mode, Direction, Rows.IsDefault ? [] : Rows, Absolute, Moment)
{
    public override string Name => nameof(AssignFrameLoadProfile);
    private protected override string? RowProblem => Problem(Uniform, Rows);

    public static string? Problem(double uniform, ImmutableArray<LoadOrdinate> rows)
    {
        if (rows.Length == 1) return "The table needs at least two rows.";
        if (rows.Zip(rows.Skip(1)).Any(x => !(x.Second.Distance > x.First.Distance))) return "Put the distances in increasing order.";
        return rows.IsEmpty && uniform == 0 ? "Enter a load." : null;
    }

    private protected override IEnumerable<IObjectLoad> Place(GeometryEdit edit, ObjectId target, ImmutableArray<LoadOrdinate> rows)
    {
        FrameDistributedLoad Line(LoadOrdinate a, LoadOrdinate b) => new(edit.NextId(), target, Pattern, Direction, a.Value, b.Value, a.Distance, b.Distance, Moment);
        if (Uniform != 0) yield return Line(new(0, Uniform), new(1, Uniform));
        foreach (var (a, b) in rows.Zip(rows.Skip(1))) yield return Line(a, b);
    }

    protected override bool Matches(IObjectLoad load) => load is FrameDistributedLoad x && x.Pattern == Pattern && x.Moment == Moment;
}
