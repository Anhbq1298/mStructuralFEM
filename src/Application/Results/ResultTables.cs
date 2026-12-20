using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Results;

/// <summary>Builds result tables of a run. A combination with two ends gives a Max and a Min row for each item.</summary>
public sealed class ResultTables(AnalysisRun run, ImmutableArray<StoryDefinition> stories)
{
    private static readonly string[] Forces = ["FX", "FY", "FZ"];
    private static readonly string[] Moments = ["MX", "MY", "MZ"];
    private static readonly ResultColumn[] Vector = [.. Forces.Select(n => new ResultColumn(n, ResultQuantity.Force)), .. Moments.Select(n => new ResultColumn(n, ResultQuantity.Moment))];
    private readonly Lazy<StoryDrift> drift = new(() => StoryDrift.Find(run.Model, stories));

    public AnalysisRun Run => run;

    /// <summary>The same tables for one study that was solved outside a session.</summary>
    public static ResultTables Of(Study study) => new(new(study.Model, [new("Study", study.Result,
        study.StoryPDelta ? Tangent.StoryMass : study.LoadPDelta ? Tangent.Preload : Tangent.Elastic)], [], []), []);

    /// <summary>Tables that have rows for a case or combination.</summary>
    public ImmutableArray<ResultTableKind> Available(ResultSource source)
    {
        var result = source.IsCombination ? null : run.Cases.First(c => c.Name == source.Name).Result;
        bool modes = result is { Modes.IsEmpty: false };
        // A modal case of the model has no loads, so its displacements are all zero.
        bool forces = !modes || result!.U.Any(u => u != 0);
        var kinds = ImmutableArray.CreateBuilder<ResultTableKind>();
        if (forces)
        {
            kinds.AddRange(ResultTableKind.BaseReactions, ResultTableKind.JointReactions, ResultTableKind.JointDisplacements);
            if (!drift.Value.Pairs.IsEmpty) kinds.Add(ResultTableKind.StoryDrifts);
            if (!run.Model.Frames.IsEmpty) kinds.Add(ResultTableKind.FrameForces);
            if (run.Cases.Any(c => !c.Result.Store.Shells.IsEmpty)) kinds.Add(ResultTableKind.ShellForces);
        }
        if (modes) kinds.Add(ResultTableKind.Modes);
        return kinds.ToImmutable();
    }

    public ResultTable Create(ResultTableKind kind, ResultSource source, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var nodes = run.Model.Nodes;
        return kind switch
        {
            ResultTableKind.BaseReactions => Rows(kind, [], Vector, source, r => r.Base, 1, _ => [], token),
            ResultTableKind.JointReactions => Rows(kind, Text("Story", "Joint"), Vector, source, r => r.Reactions, nodes.Length,
                i => [nodes[i].Story, nodes[i].Point], token, (i, zero) => nodes[i].Restraints != 0 || !zero),
            ResultTableKind.JointDisplacements => Rows(kind, Text("Story", "Joint"),
                [.. new[] { "UX", "UY", "UZ" }.Select(n => new ResultColumn(n, ResultQuantity.Length)), .. new[] { "RX", "RY", "RZ" }.Select(n => new ResultColumn(n, ResultQuantity.Angle))],
                source, r => r.U, nodes.Length, i => [nodes[i].Story, nodes[i].Point], token),
            ResultTableKind.StoryDrifts => Drifts(source, token),
            ResultTableKind.FrameForces => Frames(source, token),
            ResultTableKind.ShellForces => Shells(source, token),
            ResultTableKind.Modes => Modes(source),
            _ => throw new InvalidDataException("Unknown result table.")
        };
    }

    private static ResultColumn[] Text(params string[] names) => [.. names.Select(n => new ResultColumn(n, ResultQuantity.Text))];

    /// <param name="keep">Says whether to list an item, given its index and whether all its values are zero.</param>
    private ResultTable Rows(ResultTableKind kind, ResultColumn[] labels, ResultColumn[] values, ResultSource source,
        Func<BuildingResult, ImmutableArray<double>> read, int count, Func<int, object[]> label, CancellationToken token, Func<int, bool, bool>? keep = null)
    {
        var range = run.Read(source, read, token);
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<object>>();
        int width = values.Length;
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            var low = range.Lower.AsSpan(i * width, width);
            var high = range.Upper.AsSpan(i * width, width);
            if (keep != null && !keep(i, !low.ContainsAnyExcept(0.0) && !high.ContainsAnyExcept(0.0))) continue;
            if (range.IsSingle)
            {
                rows.Add([.. label(i), .. low.ToArray().Cast<object>()]);
                continue;
            }
            rows.Add([.. label(i), "Max", .. high.ToArray().Cast<object>()]);
            rows.Add([.. label(i), "Min", .. low.ToArray().Cast<object>()]);
        }
        return new(kind, [.. labels, .. range.IsSingle ? [] : Text("Step"), .. values], rows.ToImmutable());
    }

    private ResultTable Frames(ResultSource source, CancellationToken token)
    {
        var layout = run.Cases[0].Result.Store.Frames;
        return Rows(ResultTableKind.FrameForces, [.. Text("Story", "Frame", "Element"), new("Station", ResultQuantity.Length)],
            [.. new[] { "P", "V2", "V3" }.Select(n => new ResultColumn(n, ResultQuantity.Force)), .. new[] { "T", "M2", "M3" }.Select(n => new ResultColumn(n, ResultQuantity.Moment))],
            source, r => [.. r.Store.Frames.SelectMany(f => new[] { f.P, f.V2, f.V3, f.T, f.M2, f.M3 })], layout.Length,
            i => [layout[i].Owner.Story, layout[i].Owner.Label, layout[i].Element, layout[i].Station], token);
    }

    private ResultTable Shells(ResultSource source, CancellationToken token)
    {
        var layout = run.Cases[0].Result.Store.Shells;
        return Rows(ResultTableKind.ShellForces, Text("Story", "Area", "Element"),
            [.. new[] { "F11", "F22", "F12" }.Select(n => new ResultColumn(n, ResultQuantity.ForcePerLength)),
             .. new[] { "M11", "M22", "M12" }.Select(n => new ResultColumn(n, ResultQuantity.MomentPerLength)),
             .. new[] { "V13", "V23" }.Select(n => new ResultColumn(n, ResultQuantity.ForcePerLength))],
            source, r => [.. r.Store.Shells.SelectMany(s => new[] { s.F11, s.F22, s.F12, s.M11, s.M22, s.M12, s.V13, s.V23 })], layout.Length,
            i => [layout[i].Owner.Story, layout[i].Owner.Label, layout[i].Element], token);
    }

    /// <summary>The largest drift of each story along X and Y, with the joint where it occurs.</summary>
    private ResultTable Drifts(ResultSource source, CancellationToken token)
    {
        var pairs = drift.Value.Pairs;
        var range = run.Read(source, drift.Value.Values, token);
        double Size(int i) => Math.Max(Math.Abs(range.Lower[i]), Math.Abs(range.Upper[i]));
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<object>>();
        foreach (var story in Enumerable.Range(0, pairs.Length).GroupBy(i => pairs[i].Story))
        for (int axis = 0; axis < 2; axis++)
        {
            int at = story.MaxBy(i => Size(2 * i + axis));
            var top = run.Model.Nodes[pairs[at].Top];
            rows.Add([story.Key, axis == 0 ? "X" : "Y", Size(2 * at + axis), top.Point, top.Position.X, top.Position.Y, top.Position.Z]);
        }
        return new(ResultTableKind.StoryDrifts, [.. Text("Story", "Direction"), new("Drift", ResultQuantity.Number), .. Text("Joint"),
            .. new[] { "X", "Y", "Z" }.Select(n => new ResultColumn(n, ResultQuantity.Length))], rows.ToImmutable());
    }

    private ResultTable Modes(ResultSource source)
    {
        var modes = run.Cases.First(c => c.Name == source.Name).Result.Modes;
        string[] names = ["UX", "UY", "RZ"];
        var sum = new double[names.Length];
        var rows = modes.Select((mode, i) =>
        {
            for (int k = 0; k < sum.Length; k++) sum[k] += mode.Participation[k];
            return ImmutableArray.Create<object>([(double)(i + 1), mode.Period, 1 / mode.Period, .. mode.Participation.Take(3).Cast<object>(), .. sum.Cast<object>()]);
        });
        return new(ResultTableKind.Modes, [new("Mode", ResultQuantity.Number), new("Period", ResultQuantity.Seconds), new("Frequency", ResultQuantity.Hertz),
            .. names.Select(n => new ResultColumn(n, ResultQuantity.Percent)), .. names.Select(n => new ResultColumn("Sum " + n, ResultQuantity.Percent))], [.. rows]);
    }
}
