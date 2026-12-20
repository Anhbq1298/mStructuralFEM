using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Puts rows of loads on frames. Distances in metres become fractions of the length of each frame.</summary>
public abstract record FrameRowsCommand(ImmutableArray<ObjectId> Members, LoadPatternId Pattern, LoadEditMode Mode, LoadDirection Direction,
    ImmutableArray<LoadOrdinate> Rows, bool Absolute, bool Moment) : LoadCommand(Members, Mode)
{
    private const double Tolerance = 1e-12;

    /// <summary>The distance lies on a frame of this length. Rounding in a typed length is accepted.</summary>
    public static bool Fits(double distance, double length) => distance >= 0 && distance <= length * (1 + Tolerance);

    /// <summary>Why the rows cannot be applied, or null.</summary>
    private protected abstract string? RowProblem { get; }

    private protected abstract IEnumerable<IObjectLoad> Place(GeometryEdit edit, ObjectId target, ImmutableArray<LoadOrdinate> rows);

    private protected sealed override IEnumerable<IObjectLoad> Build(GeometryEdit edit)
    {
        if (RowProblem is { } problem) throw new InvalidDataException(problem);
        var points = Absolute ? edit.Model.Points.ToDictionary(p => p.Id) : [];
        var frames = Absolute ? edit.Model.Frames.ToDictionary(f => f.Id) : [];
        foreach (var target in Members)
        {
            double length = !Absolute ? 1 : frames.TryGetValue(target, out var frame) ? frame.Length(points)
                : throw new InvalidDataException("Missing FrameObject.");
            if (Rows.Any(r => !Fits(r.Distance, length))) throw new InvalidDataException("A distance lies outside a frame.");
            foreach (var load in Place(edit, target, [.. Rows.Select(r => r with { Distance = Math.Min(1, r.Distance / length) })])) yield return load;
        }
    }
}
