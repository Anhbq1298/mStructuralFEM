using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Lists the values of a response in a fixed order, and puts combined values back.</summary>
internal static class ResponseReader
{
    public static ImmutableArray<double> Frames(BuildingResult r) => [.. r.Store.Frames.SelectMany(f => new[] { f.P, f.V2, f.V3, f.T, f.M2, f.M3 })];

    public static ImmutableArray<double> Shells(BuildingResult r) =>
        [.. r.Store.Shells.SelectMany(s => new[] { s.F11, s.F22, s.F12, s.M11, s.M22, s.M12, s.V13, s.V23 })];

    /// <param name="layout">A result of the same model, for the owners and stations.</param>
    public static Bounds Combine(BuildingResult layout, Func<Func<BuildingResult, ImmutableArray<double>>, ValueRange> combine)
    {
        var (u, reactions, total, frames, shells) = (combine(r => r.U), combine(r => r.Reactions), combine(r => r.Base), combine(Frames), combine(Shells));
        CombinedResponse Build(Func<ValueRange, ImmutableArray<double>> end) =>
            new(end(u), end(reactions), end(total), new(FrameRows(layout, end(frames)), ShellRows(layout, end(shells))));
        var lower = Build(r => r.Lower);
        return new(lower, u.IsSingle ? lower : Build(r => r.Upper));
    }

    private static ImmutableArray<FrameStation> FrameRows(BuildingResult layout, ImmutableArray<double> v) => [.. layout.Store.Frames.Select((row, i) => row with
    {
        P = v[6 * i],
        V2 = v[6 * i + 1],
        V3 = v[6 * i + 2],
        T = v[6 * i + 3],
        M2 = v[6 * i + 4],
        M3 = v[6 * i + 5]
    })];

    private static ImmutableArray<ShellResult> ShellRows(BuildingResult layout, ImmutableArray<double> v) => [.. layout.Store.Shells.Select((row, i) => row with
    {
        F11 = v[8 * i],
        F22 = v[8 * i + 1],
        F12 = v[8 * i + 2],
        M11 = v[8 * i + 3],
        M22 = v[8 * i + 4],
        M12 = v[8 * i + 5],
        V13 = v[8 * i + 6],
        V23 = v[8 * i + 7]
    })];
}
