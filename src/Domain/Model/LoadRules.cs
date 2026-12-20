using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

internal static class LoadRules
{
    private static bool Finite(V3 v) => double.IsFinite(v.X) && double.IsFinite(v.Y) && double.IsFinite(v.Z);

    public static void Validate(PhysicalModel model, DiagnosticBag bag, CancellationToken token)
    {
        var d = model.Definitions;
        var patterns = d.LoadPatterns.Where(p => p != null).Select(p => p.Id).ToHashSet();
        Definitions(d, patterns, bag);
        if (model.Loads is not { } loads) return;
        if (loads.HasNull)
        {
            bag.Error("MS1206", new("Document", "Loads"), "Null load assignment or list.");
            return;
        }
        var points = model.Points.Where(p => p != null).Select(p => p.Id).ToHashSet();
        var frames = model.Frames.Where(f => f != null).Select(f => f.Id).ToHashSet();
        var areas = model.Areas.Where(a => a is { Role: not AreaRole.Opening }).Select(a => a.Id).ToHashSet();
        var ids = model.Objects().Select(o => o.Id).ToHashSet();
        var sets = d.LoadSets.IsDefault ? [] : d.LoadSets.Where(s => s != null).Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        var referenced = new HashSet<ObjectId>();
        foreach (var load in loads.ObjectLoads())
        {
            token.ThrowIfCancellationRequested();
            var at = new ObjectRef(load.GetType().Name, load.Id.Value.ToString(), Id: load.Id);
            if (load.Id.Value == Guid.Empty || !ids.Add(load.Id)) bag.Error("MS1206", at, "Missing or repeated load ID.");
            bool valid = load switch
            {
                PointForce x => points.Contains(x.Target) && Finite(x.Force) && Finite(x.Moment),
                PointDisplacement x => points.Contains(x.Target) && Finite(x.Translation) && Finite(x.Rotation),
                FrameConcentratedLoad x => frames.Contains(x.Target) && Enum.IsDefined(x.Direction) && double.IsFinite(x.Value) && x.Position is >= 0 and <= 1,
                FrameDistributedLoad x => frames.Contains(x.Target) && Enum.IsDefined(x.Direction) && double.IsFinite(x.Start) && double.IsFinite(x.End) &&
                    x.From >= 0 && x.From < x.To && x.To <= 1,
                AreaUniformLoad x => areas.Contains(x.Target) && Enum.IsDefined(x.Direction) && double.IsFinite(x.Value),
                AreaLoadSet x => areas.Contains(x.Target) && sets.Contains(x.LoadSet) && referenced.Add(x.Target),
                _ => false
            };
            if (!valid) bag.Error("MS1206", at, "Invalid target, value, position or load set. An area holds one load set.");
            if (load is IPatternLoad p && !patterns.Contains(p.Pattern)) bag.Error("MS1206", at, $"Unknown load pattern {p.Pattern.Value}.");
        }
        foreach (var same in loads.PointDisplacements.GroupBy(x => (x.Target, x.Pattern)).Where(g => g.Count() > 1))
        {
            bag.Error("MS1206", new("PointDisplacement", same.Key.Pattern.Value, Id: same.Key.Target), "A joint holds one prescribed movement per pattern.");
        }
        var floors = model.Points.Where(p => p?.Diaphragm != null).Select(p => (p.Diaphragm!, p.Story))
            .Concat(model.Areas.Where(a => a?.Diaphragm != null).Select(a => (a.Diaphragm!, a.Story))).ToHashSet();
        foreach (var load in loads.Diaphragm)
        {
            if (load.Id.Value == Guid.Empty || !ids.Add(load.Id) || !patterns.Contains(load.Pattern) || !floors.Contains((load.Diaphragm ?? "", load.Story)) ||
                !Enum.IsDefined(load.Point) || !new[] { load.FX, load.FY, load.MZ, load.X, load.Y }.All(double.IsFinite))
            {
                bag.Error("MS1206", new("DiaphragmLoad", load.Diaphragm ?? "?", load.Story.Value ?? "", load.Id),
                    "Invalid value or pattern, or no joint of this diaphragm on the story.");
            }
        }
    }

    private static void Definitions(Definitions d, HashSet<LoadPatternId> patterns, DiagnosticBag bag)
    {
        void Error(string kind, string? name, string message) => bag.Error("MS1206", new(kind, name ?? "?"), message);
        HashSet<string> Names<T>(ImmutableArray<T> items, string kind, Func<T, string> name) where T : class
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items.IsDefault ? [] : items)
            {
                if (item == null || string.IsNullOrWhiteSpace(name(item)) || !names.Add(name(item))) Error(kind, item == null ? null : name(item), $"Missing or repeated {kind} name.");
            }
            return names;
        }
        if (d.MassSource is { Loads.IsDefault: false } source)
        {
            foreach (var load in source.Loads)
            {
                var pattern = d.LoadPatterns.FirstOrDefault(p => p?.Id == load?.Pattern);
                if (load == null || pattern == null || !double.IsFinite(load.Factor) || load.Factor < 0) Error("MassSource", source.Name, "Invalid mass pattern or factor.");
                else if (source.IncludeElements && pattern.SelfWeightMultiplier != 0)
                {
                    Error("MassSource", source.Name, $"Pattern {pattern.Id.Value} carries self-weight, which element mass already counts.");
                }
            }
        }
        foreach (var s in d.ShellSections.Where(s => s?.Distribution != null))
        {
            if (!Enum.IsDefined(s.Distribution!.Value) || s.Distribution != GravityDistribution.Direct && s.Modeling != ShellModelingType.Membrane)
            {
                Error("ShellSection", s.Id.Value, "Only a membrane section can pass gravity load one way or two ways.");
            }
        }
        Names(d.LoadSets, "UniformLoadSet", x => x.Name);
        foreach (var set in d.LoadSets.IsDefault ? [] : d.LoadSets.Where(x => x != null))
        {
            if (set.Rows.IsDefaultOrEmpty || set.Rows.Any(r => r == null || !patterns.Contains(r.Pattern) || !double.IsFinite(r.Value)) ||
                set.Rows.Select(r => r.Pattern).Distinct().Count() != set.Rows.Length)
            {
                Error("UniformLoadSet", set.Name, "Use one finite value per known pattern.");
            }
        }
        var spectra = Names(d.Spectra, "SpectrumFunction", x => x.Name);
        foreach (var f in d.Spectra.IsDefault ? [] : d.Spectra.Where(x => x != null))
        {
            if (f.Points.IsDefault || f.Points.Length < 2 || f.Points.Any(p => p == null || !(p.Period >= 0) || !double.IsFinite(p.Period) ||
                !(p.Acceleration >= 0) || !double.IsFinite(p.Acceleration)) || f.Points.Zip(f.Points.Skip(1)).Any(x => x.Second.Period <= x.First.Period))
            {
                Error("SpectrumFunction", f.Name, "Use two or more points with rising periods and nonnegative values.");
            }
        }
        var names = Names(d.Cases, "LoadCase", x => x.Name);
        var cases = (d.Cases.IsDefault ? [] : d.Cases.Where(c => c?.Name != null)).DistinctBy(c => c.Name).ToDictionary(c => c.Name, StringComparer.Ordinal);
        bool Nonlinear(string? name) => name != null && cases.TryGetValue(name, out var c) && c.Options is NonlinearStaticOptions;
        foreach (var c in cases.Values)
        {
            if (c.Stiffness == null || c.Options == null || c.Loads.IsDefault || !Enum.IsDefined(c.Stiffness.Source) ||
                c.Loads.Any(l => l == null || !double.IsFinite(l.Factor) || l is PatternCaseLoad p && !patterns.Contains(p.Pattern) ||
                    l is AccelerationCaseLoad a && !Enum.IsDefined(a.Direction)))
            {
                Error("LoadCase", c.Name, "Missing options, or an invalid load.");
                continue;
            }
            if (c.Stiffness.Source == StiffnessSource.EndOfCase ? !Nonlinear(c.Stiffness.Case) || c.Stiffness.Case == c.Name : c.Stiffness.Case != null)
            {
                Error("LoadCase", c.Name, "Stiffness can come only from the end of another nonlinear case.");
            }
            string? problem = c.Options switch
            {
                ModalOptions m when m.MinimumModes < 1 || m.MaximumModes < m.MinimumModes || !Enum.IsDefined(m.Method) || !double.IsFinite(m.ShiftHz) ||
                    !(m.CutoffHz >= 0) || !double.IsFinite(m.CutoffHz) || !Positive(m.Tolerance) => "Invalid mode counts, frequencies or tolerance.",
                NonlinearStaticOptions n when n.MaximumSteps < 1 || n.MaximumNullSteps < 0 || n.MaximumConstantStiffnessIterations < 0 ||
                    n.MaximumNewtonIterations < 0 || n.SavedSteps < 1 || !Positive(n.Tolerance) || !Enum.IsDefined(n.Geometry) ||
                    n.Control is { } control && (!Enum.IsDefined(control.Component) || !double.IsFinite(control.Target)) => "Invalid step or iteration controls.",
                NonlinearStaticOptions { ContinueFrom: { } from } when !Nonlinear(from) => $"Cannot continue from {from}. Choose a nonlinear case.",
                NonlinearStaticOptions when c.Stiffness.Source != StiffnessSource.Unstressed => "A nonlinear case takes its state from ContinueFrom.",
                BucklingOptions b when b.Modes < 1 || !Positive(b.Tolerance) || c.Loads.IsEmpty => "Give a reference load, a mode count and a tolerance.",
                ResponseSpectrumOptions r when !cases.TryGetValue(r.ModalCase ?? "", out var modal) || modal.Options is not ModalOptions => "Choose a modal case.",
                ResponseSpectrumOptions r when r.Spectra.IsDefaultOrEmpty || r.Spectra.Any(s => s == null || !spectra.Contains(s.Function ?? "") ||
                    !double.IsFinite(s.Factor) || !double.IsFinite(s.AngleDegrees) || s.Direction > AccelerationDirection.UZ) ||
                    !(r.DampingRatio >= 0 && r.DampingRatio < 1) || !(r.OrthogonalFactor >= 0 && r.OrthogonalFactor <= 1) ||
                    !(r.EccentricityRatio >= 0 && r.EccentricityRatio < 1) || !Enum.IsDefined(r.Modal) || !Enum.IsDefined(r.Directional)
                    => "Invalid spectrum, damping or combination settings.",
                _ => null
            };
            if (problem != null) Error("LoadCase", c.Name, problem);
        }
        if (Cycle(cases.Keys, name => cases[name].Options is NonlinearStaticOptions { ContinueFrom: { } from } && cases.ContainsKey(from) ? [from] : []) is { } loop)
        {
            Error("LoadCase", loop, "Cases continue from each other in a loop.");
        }
        Names(d.Combinations, "Combination", x => x.Name);
        var combinations = (d.Combinations.IsDefault ? [] : d.Combinations.Where(c => c?.Name != null)).DistinctBy(c => c.Name)
            .ToDictionary(c => c.Name, StringComparer.Ordinal);
        foreach (var c in combinations.Values)
        {
            if (!Enum.IsDefined(c.Kind) || c.Terms.IsDefaultOrEmpty || c.Terms.Any(t => t == null || !double.IsFinite(t.Factor) ||
                !(t.Nested ? combinations.ContainsKey(t.Name ?? "") : names.Contains(t.Name ?? ""))))
            {
                Error("Combination", c.Name, "Use one or more known cases or combinations with finite factors.");
            }
        }
        if (Cycle(combinations.Keys, name => combinations[name].Terms.IsDefault ? [] :
            combinations[name].Terms.Where(t => t is { Nested: true } && combinations.ContainsKey(t.Name ?? "")).Select(t => t.Name)) is { } nested)
        {
            Error("Combination", nested, "Combinations contain each other in a loop.");
        }
        if (d.PDelta is { } delta && (!Enum.IsDefined(delta.Method) || !Positive(delta.Tolerance) || delta.Loads.IsDefault ||
            delta.Loads.Any(l => l == null || !patterns.Contains(l.Pattern) || !double.IsFinite(l.Factor)) ||
            delta.Method == PDeltaMethod.IterativeLoads && delta.Loads.IsEmpty))
        {
            Error("PDelta", "Preset", "Invalid method, tolerance or loads.");
        }
    }

    private static bool Positive(double v) => double.IsFinite(v) && v > 0;

    private static string? Cycle(IEnumerable<string> names, Func<string, IEnumerable<string>> next)
    {
        var state = new Dictionary<string, bool>(StringComparer.Ordinal);
        var stack = new Stack<(string Name, bool Leave)>(names.Select(n => (n, false)));
        while (stack.TryPop(out var item))
        {
            if (item.Leave)
            {
                state[item.Name] = true;
                continue;
            }
            if (state.ContainsKey(item.Name)) continue;
            state[item.Name] = false;
            stack.Push((item.Name, true));
            foreach (string other in next(item.Name))
            {
                if (state.TryGetValue(other, out bool done) && !done) return other;
                stack.Push((other, false));
            }
        }
        return null;
    }
}
