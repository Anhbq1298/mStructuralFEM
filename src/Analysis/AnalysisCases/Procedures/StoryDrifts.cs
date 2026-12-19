using Structural.Core.Units;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Story P-Delta from the masses: every drift row adds its outer product times -P/h to the stiffness.</summary>
internal static class StoryDrifts
{
    public static DriftRow[] Build(StructuralSystem system)
    {
        var building = system.Building;
        var mass = system.Mass;
        double Height(int i) => building.Nodes[i].Position.Z;
        double[] stations = building.Input == null ? [.. building.Nodes.Select(j => j.Position.Z).Distinct().Order()]
            : [.. building.Input.Stories.Select(s => s.Elevation)];
        var levels = Enumerable.Range(0, building.Nodes.Length).Where(i => mass[i] > 0 || Math.Abs(Height(i) - stations[0]) < .0005)
            .GroupBy(i => stations.MinBy(z => Math.Abs(Height(i) - z))).OrderBy(g => g.Key).ToArray();
        if (levels.Length < 2 || levels.Skip(1).Any(g => g.Sum(i => mass[i]) <= 0)) throw new InvalidDataException("Story drift requires mass at each elevation.");
        var rows = new List<DriftRow>();
        double load = 0;
        for (int j = levels.Length - 1; j > 0; j--)
        {
            var upper = levels[j];
            var lower = levels[j - 1];
            double a = upper.Sum(i => mass[i]), b = lower.Sum(i => mass[i]);
            load += a * SiUnits.StandardGravity;
            double coefficient = -load / (upper.Key - lower.Key);
            int[] ids = [.. upper, .. lower];
            double[] values = [.. upper.Select(i => mass[i] / a), .. lower.Select(i => b > 0 ? -mass[i] / b : -1d / lower.Count())];
            for (int axis = 0; axis < 2; axis++) rows.Add(new([.. ids.Select(i => 6 * i + axis)], values, coefficient));
        }
        return [.. rows];
    }

    public static void AddForce(IEnumerable<DriftRow> rows, double[] u, double[] force)
    {
        foreach (var (ids, values, coefficient) in rows)
        {
            double drift = ids.Select((id, i) => u[id] * values[i]).Sum();
            for (int i = 0; i < ids.Length; i++) force[ids[i]] += coefficient * values[i] * drift;
        }
    }
}
