using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Results;

/// <summary>Finds joints on one vertical line at neighbouring stories. The drift is their relative displacement over their height difference.</summary>
internal sealed class StoryDrift
{
    private const double Tolerance = 1e-6;
    private readonly Building model;

    private StoryDrift(Building model, ImmutableArray<(string Story, int Top, int Bottom)> pairs)
    {
        this.model = model;
        Pairs = pairs;
    }

    public ImmutableArray<(string Story, int Top, int Bottom)> Pairs { get; }

    public static StoryDrift Find(Building model, ImmutableArray<StoryDefinition> stories)
    {
        var levels = stories.IsDefault ? [] : stories.OrderBy(s => s.Elevation).ToArray();
        var lines = new Dictionary<(long, long), List<(int Level, int Node)>>();
        for (int i = 0; i < model.Nodes.Length; i++)
        {
            var at = model.Nodes[i].Position;
            int level = Array.FindIndex(levels, s => Math.Abs(s.Elevation - at.Z) <= Tolerance);
            if (level < 0) continue;
            var key = ((long)Math.Round(at.X / Tolerance), (long)Math.Round(at.Y / Tolerance));
            if (!lines.TryGetValue(key, out var line)) lines.Add(key, line = []);
            line.Add((level, i));
        }
        return new(model, [.. lines.Values.SelectMany(line => line.OrderBy(x => x.Level).ToArray() is var rows
            ? rows.Zip(rows.Skip(1)).Where(x => x.Second.Level == x.First.Level + 1).Select(x => (x.Second.Level, x.Second.Node, x.First.Node)) : [])
            .OrderByDescending(x => x.Level).ThenBy(x => x.Item2).Select(x => (levels[x.Level].Id.Value, x.Item2, x.Item3))]);
    }

    /// <summary>Two values per pair, along X and Y.</summary>
    public ImmutableArray<double> Values(BuildingResult result) => [.. Pairs.SelectMany(p =>
    {
        double height = model.Nodes[p.Top].Position.Z - model.Nodes[p.Bottom].Position.Z;
        return Enumerable.Range(0, 2).Select(axis => (result.U[6 * p.Top + axis] - result.U[6 * p.Bottom + axis]) / height);
    })];
}
