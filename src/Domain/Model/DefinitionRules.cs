using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

internal static class DefinitionRules
{
    public static void Validate(PhysicalModel model, DiagnosticBag bag, CancellationToken token)
    {
        var d = model.Definitions;
        HashSet<string>? Names<T>(ImmutableArray<T> items, string kind, Func<T, string> name, Func<T, bool> valid) where T : class
        {
            if (items.IsDefault)
            {
                return null;
            }
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                token.ThrowIfCancellationRequested();
                if (item == null || string.IsNullOrWhiteSpace(name(item)) || !names.Add(name(item)) || !valid(item))
                {
                    bag.Error("MS1201", new(kind, item == null ? "?" : name(item) ?? "?"), $"Invalid or duplicate {kind}.");
                }
            }
            return names;
        }
        foreach (var group in (d.Names.IsDefault ? [] : d.Names).GroupBy(n => n?.Kind))
        {
            token.ThrowIfCancellationRequested();
            if (group.Key is not { } kind || !Enum.IsDefined(kind) || group.Any(n => string.IsNullOrWhiteSpace(n.Name) || n.Name == n.Key) ||
                group.Select(n => n.Key).Distinct().Count() != group.Count())
            {
                bag.Error("MS1201", new("DefinitionName", group.Key?.ToString() ?? "?"), "Use one name, different from the key, for each renamed definition.");
                continue;
            }
            var keys = d.Keys(kind).ToHashSet(StringComparer.Ordinal);
            foreach (var lost in group.Where(n => !keys.Contains(n.Key))) bag.Error("MS1202", new(kind.ToString(), lost.Name), "A name without a definition.");
            foreach (var same in keys.GroupBy(k => d.NameOf(kind, k)).Where(g => g.Count() > 1))
            {
                bag.Error("MS1201", new(kind.ToString(), same.Key), "Two definitions show the same name.");
            }
        }
        static bool Nonnegative(double v) => double.IsFinite(v) && v >= 0;
        var diaphragms = Names(d.Diaphragms, "Diaphragm", x => x.Name, x => Enum.IsDefined(x.Rigidity));
        var links = Names(d.LinkProperties, "LinkProperty", x => x.Name,
            x => x.Components().All(Nonnegative) && Color(x.Color));
        var groups = Names(d.Groups, "Group", x => x.Name, x => Color(x.Color));
        Names(d.Grids, "GridSystem", x => x.Name, x => double.IsFinite(x.X) && double.IsFinite(x.Y) &&
            double.IsFinite(x.RotationDegrees) && !x.Lines.IsDefault && x.Lines.All(line => line != null &&
                !string.IsNullOrWhiteSpace(line.Label) && double.IsFinite(line.Ordinate) && Enum.IsDefined(line.Axis)) &&
            x.Lines.Select(line => (line.Axis, line.Label)).Distinct().Count() == x.Lines.Length);
        foreach (var m in d.Materials.Where(m => m != null && !Color(m.Color)))
        {
            bag.Error("MS1201", new("Material", m.Id.Value), "Use #RRGGBB for a display colour.");
        }
        foreach (var s in d.FrameSections.Where(s => s != null))
        {
            var factors = s.Modifiers?.Components();
            if (!Color(s.Color) || factors != null && (factors.Take(6).Any(v => !double.IsFinite(v) || v <= 0) ||
                factors.Skip(6).Any(v => !Nonnegative(v))))
            {
                bag.Error("MS1201", new("FrameSection", s.Id.Value), "Invalid section modifiers or display colour.");
            }
        }
        foreach (var s in d.ShellSections.Where(s => s != null))
        {
            if (!Color(s.Color) || s.Modifiers != null && !PhysicalValidation.ValidModifiers(s.Modifiers))
            {
                bag.Error("MS1201", new("ShellSection", s.Id.Value), "Invalid section modifiers or display colour.");
            }
        }
        void Known(HashSet<string>? names, string? name, string kind, IStructuralObject owner)
        {
            if (names != null && name != null && !names.Contains(name))
            {
                bag.Error("MS1202", new(kind, owner.Label, owner.Story.Value, owner.Id), $"Undefined {kind} {name}.");
            }
        }
        foreach (var p in model.Points.Where(p => p != null)) Known(diaphragms, p.Diaphragm, "Diaphragm", p);
        foreach (var a in model.Areas.Where(a => a != null)) Known(diaphragms, a.Diaphragm, "Diaphragm", a);
        if (!model.Links.IsDefault)
        {
            foreach (var l in model.Links.Where(l => l != null)) Known(links, l.Property, "LinkProperty", l);
        }
        if (groups != null)
        {
            foreach (var item in model.Objects().Where(o => !o.Groups.IsDefault))
            {
                foreach (var name in item.Groups) Known(groups, name, "Group", item);
            }
        }
    }

    private static bool Color(string? value) =>
        value == null || value.Length == 7 && value[0] == '#' && value.Skip(1).All(char.IsAsciiHexDigit);
}
