using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Interop.E2k;

/// <summary>Writes loads, load sets and linear combinations. Other cases and loads go to the report.</summary>
internal static class E2kLoadWriter
{
    private const string Unconfirmed = "No keyword confirmed against a file saved by ETABS 22.";

    public static void Write(PhysicalModel model, E2kUnits units, E2kRows rows, IReadOnlyDictionary<ObjectId, (string Label, string Story)> placed,
        ImmutableSortedDictionary<string, int>.Builder counts, Action<string, string, string> lost)
    {
        static string Q(string value) => E2kRows.Name(value);
        var d = model.Definitions;
        var loads = model.Loads ?? new();
        double line = units.NewtonsPerForce / units.MetresPerLength;
        int written = 0;
        string At(ObjectId id) => placed.TryGetValue(id, out var p) ? $"{p.Label} @ {p.Story}" : "Joint";
        if (!d.LoadSets.IsDefaultOrEmpty)
        {
            rows.Section("SHELL UNIFORM LOAD SETS");
            foreach (var set in d.LoadSets)
            {
                foreach (var row in set.Rows) rows.Add("SHELLUNIFORMLOADSET", Q(set.Name), "LOADPAT", Q(row.Pattern.Value), "VALUE", E2kRows.Number(row.Value / units.Stress));
            }
            counts["Load sets"] = d.LoadSets.Length;
        }
        rows.Section("OBJECT LOADS");
        foreach (var load in loads.ObjectLoads())
        {
            if (load is FrameDistributedLoad { Direction: LoadDirection.Gravity, Moment: false, From: 0, To: 1 } f && f.Start == f.End)
            {
                rows.Add("LINELOAD", Q(placed[f.Target].Label), Q(placed[f.Target].Story), "TYPE", Q("UNIFF"), "DIR", Q("GRAV"),
                    "LC", Q(f.Pattern.Value), "FVAL", E2kRows.Number(f.Start / line));
            }
            else if (load is AreaUniformLoad { Direction: LoadDirection.Gravity } a)
            {
                rows.Add("AREALOAD", Q(placed[a.Target].Label), Q(placed[a.Target].Story), "TYPE", Q("UNIFF"), "DIR", Q("GRAV"),
                    "LC", Q(a.Pattern.Value), "FVAL", E2kRows.Number(a.Value / units.Stress));
            }
            else if (load is AreaLoadSet s)
            {
                rows.Add("AREALOAD", Q(placed[s.Target].Label), Q(placed[s.Target].Story), "TYPE", Q("UNIFLOADSET"), Q(s.LoadSet));
            }
            else
            {
                lost(At(load.Target), "Load", $"{load.GetType().Name} in pattern {(load as IPatternLoad)?.Pattern.Value}. {Unconfirmed}");
                continue;
            }
            written++;
        }
        if (written > 0) counts["Object loads"] = written;
        foreach (var load in loads.Diaphragm) lost($"{load.Diaphragm} @ {load.Story.Value}", "Diaphragm load", Unconfirmed);

        var known = new HashSet<string>(StringComparer.Ordinal);
        if (!d.Cases.IsDefaultOrEmpty)
        {
            rows.Section("LOAD CASES");
            foreach (var item in d.Cases)
            {
                if (item is not { Options: LinearStaticOptions, Stiffness.Source: not StiffnessSource.EndOfCase } || item.Loads.Any(l => l is not PatternCaseLoad))
                {
                    lost(item.Name, "Load case", $"{item.Options.GetType().Name} with these settings. {Unconfirmed}");
                    continue;
                }
                known.Add(item.Name);
                rows.Add("LOADCASE", Q(item.Name), "TYPE", Q("Linear Static"),
                    "INITCOND", Q(item.Stiffness.Source == StiffnessSource.PresetPDelta ? "PRESET" : "NONE"));
                foreach (var load in item.Loads.Cast<PatternCaseLoad>()) rows.Add("LOADCASE", Q(item.Name), "LOADPAT", Q(load.Pattern.Value), "SF", E2kRows.Number(load.Factor));
            }
            if (known.Count > 0) counts["Load cases"] = known.Count;
        }
        if (!d.Combinations.IsDefaultOrEmpty)
        {
            rows.Section("LOAD COMBINATIONS");
            var done = new HashSet<string>(StringComparer.Ordinal);
            var left = d.Combinations.ToList();
            // Nested combinations come first, so a lost one also removes those that use it.
            while (left.FirstOrDefault(c => (c.Kind is CombinationKind.LinearAdd or CombinationKind.Envelope) && c.Terms.All(t => (t.Nested ? done : known).Contains(t.Name))) is { } next)
            {
                left.Remove(next);
                done.Add(next.Name);
                rows.Add("COMBO", Q(next.Name), "TYPE", Q(next.Kind == CombinationKind.Envelope ? "Envelope" : "Linear Add"));
                foreach (var term in next.Terms) rows.Add("COMBO", Q(next.Name), term.Nested ? "LOADCOMBO" : "LOADCASE", Q(term.Name), "SF", E2kRows.Number(term.Factor));
            }
            foreach (var c in left) lost(c.Name, "Combination", $"Kind {c.Kind}, or a term that was not written. {Unconfirmed}");
            if (done.Count > 0) counts["Combinations"] = done.Count;
        }
        if (!d.Spectra.IsDefault) foreach (var f in d.Spectra) lost(f.Name, "Spectrum function", Unconfirmed);
        if (d.PDelta is { Method: PDeltaMethod.IterativeLoads } delta)
        {
            rows.Section("ANALYSIS OPTIONS");
            rows.Add("PDELTA", "METHOD", Q("ITERATIVE"), "TOL", E2kRows.Number(delta.Tolerance));
            foreach (var load in delta.Loads) rows.Add("PDELTA", "LOAD", Q(load.Pattern.Value), "FACTOR", E2kRows.Number(load.Factor));
        }
        else if (d.PDelta != null) lost("Preset", "P-Delta options", Unconfirmed);
    }
}
