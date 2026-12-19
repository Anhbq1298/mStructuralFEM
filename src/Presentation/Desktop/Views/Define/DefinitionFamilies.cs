using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Windows;

namespace Structural.Hosts.Desktop;

/// <summary>The kinds of definition that have a manager.</summary>
internal static class DefinitionFamilies
{
    private static IEnumerable<T> All<T>(ImmutableArray<T> items) => items.IsDefault ? [] : items;

    private static Func<string?, string?, FormDescriptor> Editor(string id, string title, Func<FrameworkElement> view,
        Func<FormContext, string?, string?, DialogViewModelBase> model, double width = 400) =>
        (name, source) => new(id, name == null ? "New " + title : title, "", view, c => model(c, name, source), true, width);

    private static string Size(FormContext c, double value, int power = 1) =>
        $"{c.Units.Format(value, new(0, power))} {c.Units.Symbol(new(0, power))}";

    public static IEnumerable<DefinitionFamily> Every =>
        [Grids, Materials, FrameSections, ShellSections, Links, Diaphragms, Groups, LoadPatterns, LoadSets, LoadCases, Combinations];

    public static DefinitionFamily Grids { get; } = new(DefinitionKind.GridSystem, "Grid systems for drawing.",
        c => All(c.Model.Definitions.Grids).Select(g => new DefinitionRow(g.Name,
            $"{g.Lines.Count(l => l.Axis == GridAxis.X)} X lines, {g.Lines.Count(l => l.Axis == GridAxis.Y)} Y lines, {g.RotationDegrees:0.###} deg")),
        Editor("GridEditor", "Grid System", () => new GridEditorView(), (c, n, s) => new GridEditorViewModel(c, n, s), 460));

    public static DefinitionFamily Materials { get; } = new(DefinitionKind.Material, "Materials used by sections.",
        c => c.Model.Definitions.Materials.Select(m => new DefinitionRow(m.Id.Value,
            $"{m.Kind}, E {c.Units.Format(m.E, Dimension.Pressure)} {c.Units.Symbol(Dimension.Pressure)}")),
        Editor("MaterialEditor", "Material", () => new MaterialView(), (c, n, s) => new MaterialViewModel(c, n, s), 440));

    public static DefinitionFamily FrameSections { get; } = new(DefinitionKind.FrameSection, "Sections of beams, columns and braces.",
        c => c.Model.Definitions.FrameSections.Select(s => new DefinitionRow(s.Id.Value, s is RectangleSection r
            ? $"Rectangle {Size(c, r.Depth)} deep, {Size(c, r.Width)} wide, {s.Material.Value}" : $"General, {s.Material.Value}")),
        Editor("FrameSectionEditor", "Frame Section", () => new FrameSectionEditorView(), (c, n, s) => new FrameSectionEditorViewModel(c, n, s), 440));

    public static DefinitionFamily ShellSections { get; } = new(DefinitionKind.ShellSection, "Sections of slabs, decks and walls.",
        c => c.Model.Definitions.ShellSections.Select(s => new DefinitionRow(s.Id.Value,
            $"{(s is WallSection ? "Wall" : s is DeckSection ? "Deck" : "Slab")} {Size(c, s.Thickness)}, {s.Modeling}, {s.Material.Value}")),
        Editor("ShellSectionEditor", "Shell Section", () => new ShellSectionEditorView(), (c, n, s) => new ShellSectionEditorViewModel(c, n, s), 440));

    public static DefinitionFamily Links { get; } = new(DefinitionKind.LinkProperty, "Linear link properties.",
        c => All(c.Model.Definitions.LinkProperties).Select(l => new DefinitionRow(l.Name, $"{l.Components().Count(k => k > 0)} stiffness values")),
        Editor("LinkEditor", "Link Property", () => new LinkPropertyView(), (c, n, s) => new LinkPropertyViewModel(c, n, s), 440));

    public static DefinitionFamily Diaphragms { get; } = new(DefinitionKind.Diaphragm, "Floor diaphragms for joints and floors.",
        c => All(c.Model.Definitions.Diaphragms).Select(d => new DefinitionRow(d.Name, d.Rigidity.ToString())),
        Editor("DiaphragmEditor", "Diaphragm", () => new DiaphragmView(), (c, n, s) => new DiaphragmViewModel(c, n, s)));

    public static DefinitionFamily Groups { get; } = new(DefinitionKind.Group, "Named sets of objects.",
        c => All(c.Model.Definitions.Groups).Select(g => new DefinitionRow(g.Name, $"{c.Model.Objects().Count(o => o.Groups.Contains(g.Name))} objects")),
        Editor("GroupEditor", "Group", () => new GroupView(), (c, n, s) => new GroupViewModel(c, n, s)));

    public static DefinitionFamily LoadPatterns { get; } = new(DefinitionKind.LoadPattern, "Names that loads are assigned to.",
        c => c.Model.Definitions.LoadPatterns.Select(p => new DefinitionRow(p.Id.Value, $"{p.Type}, self-weight {p.SelfWeightMultiplier:0.###}")),
        Editor("LoadPatternEditor", "Load Pattern", () => new LoadPatternEditorView(), (c, n, s) => new LoadPatternEditorViewModel(c, n, s)));

    public static DefinitionFamily LoadSets { get; } = new(DefinitionKind.UniformLoadSet, "Shared area loads that shells refer to by name.",
        c => All(c.Model.Definitions.LoadSets).Select(x => new DefinitionRow(x.Name, string.Join(", ", x.Rows.Select(r =>
            $"{r.Pattern.Value} {c.Units.Format(r.Value, Dimension.Pressure)} {c.Units.Symbol(Dimension.Pressure)}")))),
        Editor("LoadSetEditor", "Uniform Load Set", () => new LoadSetEditorView(), (c, n, s) => new LoadSetEditorViewModel(c, n, s)));

    public static DefinitionFamily LoadCases { get; } = new(DefinitionKind.LoadCase, "Cases that an analysis can run.",
        c => All(c.Model.Definitions.Cases).Select(x => new DefinitionRow(x.Name, x.Options.GetType().Name.Replace("Options", "") +
            (x.Stiffness.Source == StiffnessSource.PresetPDelta ? ", preset P-Delta" : ""))),
        Editor("LoadCaseEditor", "Linear Static Case", () => new LoadCaseEditorView(), (c, n, s) => new LoadCaseEditorViewModel(c, n, s), 440))
    { Refuse = LoadCaseEditorViewModel.Refuse };

    public static DefinitionFamily Combinations { get; } = new(DefinitionKind.Combination, "Combinations of cases and of other combinations.",
        c => All(c.Model.Definitions.Combinations).Select(x => new DefinitionRow(x.Name,
            $"{x.Kind}: {string.Join(" + ", x.Terms.Select(t => $"{t.Factor:0.###} {t.Name}"))}")),
        Editor("CombinationEditor", "Load Combination", () => new CombinationEditorView(), (c, n, s) => new CombinationEditorViewModel(c, n, s), 460));
}
