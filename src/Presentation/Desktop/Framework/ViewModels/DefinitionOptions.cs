using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Lists of definitions for choice fields.</summary>
internal static class DefinitionOptions
{
    public static Option None { get; } = new("None", ChoiceField.None);

    public static IReadOnlyList<Option> Diaphragms(PhysicalModel model) => [None, .. model.Definitions.Diaphragms.IsDefault
        ? Names(model.Points.Select(p => p.Diaphragm).Concat(model.Areas.Select(a => a.Diaphragm)))
        : model.Definitions.Diaphragms.Select(d => new Option($"{d.Name}  ({d.Rigidity})", d.Name))];

    public static IReadOnlyList<Option> Patterns(PhysicalModel model) =>
        [.. model.Definitions.LoadPatterns.Select(p => new Option($"{p.Id.Value}  ({p.Type})", p.Id))];

    public static IReadOnlyList<Option> LoadSets(PhysicalModel model) =>
        [None, .. (model.Definitions.LoadSets.IsDefault ? [] : model.Definitions.LoadSets).Select(s => new Option(s.Name, s.Name))];

    public static IReadOnlyList<Option> FrameSections(PhysicalModel model) =>
        [.. model.Definitions.FrameSections.Select(s => new Option($"{s.Id.Value}  ({s.Material.Value})", s.Id))];

    public static IReadOnlyList<Option> ShellSections(PhysicalModel model, bool wall) =>
        [.. model.Definitions.ShellSections.Where(s => s is WallSection == wall).Select(s => new Option($"{s.Id.Value}  ({s.Modeling})", s.Id))];

    public static IReadOnlyList<Option> Materials(PhysicalModel model) =>
        [.. model.Definitions.Materials.Select(m => new Option($"{m.Id.Value}  ({m.Kind})", m.Id))];

    public static IEnumerable<Option> Names(IEnumerable<string?> names) =>
        names.OfType<string>().Distinct().Order(StringComparer.CurrentCulture).Select(n => new Option(n, n));

    public static IReadOnlyList<Option> Directions { get; } =
    [
        new("Gravity  (+ down)", LoadDirection.Gravity), new("Global X", LoadDirection.GlobalX), new("Global Y", LoadDirection.GlobalY),
        new("Global Z  (+ up)", LoadDirection.GlobalZ), new("Local 1", LoadDirection.Local1), new("Local 2", LoadDirection.Local2),
        new("Local 3", LoadDirection.Local3)
    ];
}
