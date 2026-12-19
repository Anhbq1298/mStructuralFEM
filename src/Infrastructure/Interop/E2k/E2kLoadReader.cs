using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Interop.E2k;

internal static class E2kLoadReader
{
    public static PhysicalModel Read(PhysicalModel model, ILookup<string, SourceRecord> tables, E2kUnits units,
        ImmutableArray<ExchangeItem>.Builder items, IDictionary<string, int> counts)
    {
        static InvalidDataException Error(SourceRecord row, string message) => new($"MS1802 Line {row.Line} {row.Type}. {message}");
        void Lost(SourceRecord row, string message) =>
            items.Add(new(string.Join(" @ ", row.Fields.Take(row.Type.EndsWith("LOAD", StringComparison.Ordinal) ? 2 : 1)), row.Type, ExchangeOutcome.NotTransferred, message));
        var d = model.Definitions;
        var patterns = d.LoadPatterns.Select(p => p.Id.Value).ToHashSet(StringComparer.Ordinal);
        double line = units.NewtonsPerForce / units.MetresPerLength;

        var sets = new Dictionary<string, List<LoadSetRow>>(StringComparer.Ordinal);
        foreach (var row in tables["SHELLUNIFORMLOADSET"])
        {
            if (row.Fields is not [var name, "LOADPAT", var pattern, "VALUE", var value]) throw Error(row, "Expected LOADPAT and VALUE.");
            if (!patterns.Contains(pattern))
            {
                Lost(row, $"Pattern {pattern} was not read.");
                continue;
            }
            if (!sets.TryGetValue(name, out var list)) sets.Add(name, list = []);
            list.Add(new(new(pattern), EtabsCatalog.Number(row, value) * units.Stress));
        }
        var frames = model.Frames.ToDictionary(f => (f.Label, f.Story.Value), f => f.Id);
        var areas = model.Areas.ToDictionary(a => (a.Label, a.Story.Value), a => a.Id);
        var loads = new LoadAssignments();
        foreach (var row in tables["LINELOAD"].Concat(tables["AREALOAD"]))
        {
            bool area = row.Type == "AREALOAD";
            if (row.Fields.Length < 4 || !(area ? areas : frames).TryGetValue((row.Fields[0], row.Fields[1]), out var target)) throw Error(row, "Unknown object.");
            if (area && row.Fields is [_, _, "TYPE", "UNIFLOADSET", var set])
            {
                if (sets.ContainsKey(set)) loads = loads with { AreaLoadSets = loads.AreaLoadSets.Add(new(ObjectId.New(), target, set)) };
                else Lost(row, $"Load set {set} was not read.");
                continue;
            }
            if (row.Fields is not [_, _, "TYPE", "UNIFF", "DIR", "GRAV", "LC", var pattern, "FVAL", var text] || !patterns.Contains(pattern))
            {
                Lost(row, "Only uniform gravity loads in known patterns are read.");
                continue;
            }
            double value = EtabsCatalog.Number(row, text);
            loads = area ? loads with { AreaUniform = loads.AreaUniform.Add(new(ObjectId.New(), target, new(pattern), LoadDirection.Gravity, value * units.Stress)) }
                : loads with { FrameDistributed = loads.FrameDistributed.Add(new(ObjectId.New(), target, new(pattern), LoadDirection.Gravity, value * line, value * line)) };
        }

        var cases = ImmutableArray.CreateBuilder<LoadCaseDefinition>();
        foreach (var group in tables["LOADCASE"].GroupBy(r => r.Fields.FirstOrDefault() ?? "", StringComparer.Ordinal))
        {
            var head = group.First();
            var terms = new List<ICaseLoad>();
            string? initial = head.Fields is [_, "TYPE", _, "INITCOND", var text] ? text : null;
            bool plain = head.Fields is [_, "TYPE", "Linear Static"] or [_, "TYPE", "Linear Static", "INITCOND", "NONE" or "PRESET"];
            var stiffness = new CaseStiffness(initial == "PRESET" ? StiffnessSource.PresetPDelta : StiffnessSource.Unstressed);
            foreach (var row in group.Skip(1))
            {
                if (row.Fields is [_, "LOADPAT", var pattern, "SF", var factor] && patterns.Contains(pattern))
                {
                    terms.Add(new PatternCaseLoad(new(pattern), EtabsCatalog.Number(row, factor)));
                }
                else plain = false;
            }
            if (plain) cases.Add(new(group.Key, stiffness, [.. terms], new LinearStaticOptions()));
            else Lost(head, "Only linear static cases with load patterns are read.");
        }
        var known = cases.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        int designTags = 0;
        var read = new List<(SourceRecord Head, CombinationDefinition? Value)>();
        foreach (var group in tables["COMBO"].GroupBy(r => r.Fields.FirstOrDefault() ?? "", StringComparer.Ordinal))
        {
            var head = group.First();
            var terms = new List<CombinationTerm>();
            CombinationKind? kind = head.Fields is not [_, "TYPE", var name22] ? null
                : name22 == "Linear Add" ? CombinationKind.LinearAdd
                : name22 == "Envelope" ? CombinationKind.Envelope : null;
            bool plain = kind != null;
            foreach (var row in group.Skip(1))
            {
                if (row.Fields is [_, "DESIGN", ..])
                {
                    designTags++;
                    continue;
                }
                if (row.Fields is [_, "LOADCASE" or "LOADCOMBO", var name, "SF", var factor]) terms.Add(new(name, EtabsCatalog.Number(row, factor), row.Fields[1] == "LOADCOMBO"));
                else plain = false;
            }
            read.Add((head, plain && terms.Count > 0 ? new(group.Key, kind!.Value, [.. terms]) : null));
        }
        // Keep only combinations whose terms were all read.
        var kept = new HashSet<string>(StringComparer.Ordinal);
        while (read.FirstOrDefault(c => c.Value != null && !kept.Contains(c.Value.Name) &&
            c.Value.Terms.All(t => (t.Nested ? kept : known).Contains(t.Name))).Value is { } next) kept.Add(next.Name);
        foreach (var (head, value) in read.Where(c => c.Value == null || !kept.Contains(c.Value.Name)))
        {
            Lost(head, "Only linear and envelope combinations of cases that were read are supported.");
        }
        if (designTags > 0) items.Add(new($"{designTags} record(s)", "COMBO", ExchangeOutcome.NotTransferred, "Design tags are not read yet."));
        ImmutableArray<CombinationDefinition> combinations = [.. read.Where(c => c.Value != null && kept.Contains(c.Value.Name)).Select(c => c.Value!)];

        PDeltaOptions? delta = null;
        if (tables["PDELTA"].Any())
        {
            var options = tables["PDELTA"].ToArray();
            var terms = options.Skip(1).Select(r => r.Fields is ["LOAD", var pattern, "FACTOR", var factor] && patterns.Contains(pattern)
                ? new PatternCaseLoad(new(pattern), EtabsCatalog.Number(r, factor)) : null).ToArray();
            if (options[0].Fields is ["METHOD", "ITERATIVE", "TOL", var tolerance] && terms.Length > 0 && terms.All(t => t != null))
            {
                delta = new(PDeltaMethod.IterativeLoads, EtabsCatalog.Number(options[0], tolerance), [.. terms.Select(t => t!)]);
            }
            else items.Add(new("Preset", "PDELTA", ExchangeOutcome.NotTransferred, "Only the iterative method with known patterns is read."));
        }
        if (tables["MASSSOURCE"].FirstOrDefault() is { } source22)
        {
            // These are the only settings the model can hold or that change nothing here.
            string[] expected = ["INCLUDEELEMENTS Yes", "INCLUDEADDEDMASS No", "INCLUDELATERALMASS Yes", "INCLUDEVERTICALMASS No", "ISDEFAULT Yes", "INCLUDEMOVE No"];
            var other = source22.Fields.Skip(1).Chunk(2).Select(x => string.Join(' ', x)).Except(expected).Where(x => !x.StartsWith("INCLUDELOADS ", StringComparison.Ordinal)).ToArray();
            if (other.Length > 0) Lost(source22, "Ignored " + string.Join(", ", other) + ".");
        }

        var mass = ImmutableArray.CreateBuilder<MassLoad>();
        foreach (var row in tables["MASSSOURCELOAD"])
        {
            if (row.Fields is [var source, var pattern, var factor] && source == d.MassSource.Name && patterns.Contains(pattern)) mass.Add(new(new(pattern), EtabsCatalog.Number(row, factor)));
            else Lost(row, "Only the first mass source with known patterns is read.");
        }
        int written = loads.ObjectLoads().Count();
        if (sets.Count > 0) counts["Load sets"] = sets.Count;
        if (written > 0) counts["Object loads"] = written;
        if (cases.Count > 0) counts["Load cases"] = cases.Count;
        if (combinations.Length > 0) counts["Combinations"] = combinations.Length;
        return model with
        {
            Loads = written == 0 ? null : loads,
            Definitions = d with
            {
                LoadSets = sets.Count == 0 ? default : [.. sets.Select(s => new UniformLoadSet(s.Key, [.. s.Value]))],
                Cases = cases.Count == 0 ? default : cases.ToImmutable(),
                Combinations = combinations.IsEmpty ? default : combinations,
                PDelta = delta,
                MassSource = mass.Count == 0 ? d.MassSource : d.MassSource with { Loads = mass.ToImmutable() }
            }
        };
    }
}
