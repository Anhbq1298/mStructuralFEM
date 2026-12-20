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

    public static FormDescriptor Resolve(DefinitionRequest request)
    {
        var create = request.Kind switch
        {
            DefinitionKind.GridSystem => Editor("GridEditor", "Grid System", () => new GridEditorView(), (c, n, s) => new GridEditorViewModel(c, n, s), 460),
            DefinitionKind.Material => Editor("MaterialEditor", "Material", () => new MaterialView(), (c, n, s) => new MaterialViewModel(c, n, s), 440),
            DefinitionKind.FrameSection => Editor("FrameSectionEditor", "Frame Section", () => new FrameSectionEditorView(), (c, n, s) => new FrameSectionEditorViewModel(c, n, s), 440),
            DefinitionKind.ShellSection => Editor("ShellSectionEditor", "Shell Section", () => new ShellSectionEditorView(), (c, n, s) => new ShellSectionEditorViewModel(c, n, s), 440),
            DefinitionKind.LinkProperty => Editor("LinkEditor", "Link Property", () => new LinkPropertyView(), (c, n, s) => new LinkPropertyViewModel(c, n, s), 440),
            DefinitionKind.Diaphragm => Editor("DiaphragmEditor", "Diaphragm", () => new DiaphragmView(), (c, n, s) => new DiaphragmViewModel(c, n, s)),
            DefinitionKind.Group => Editor("GroupEditor", "Group", () => new GroupView(), (c, n, s) => new GroupViewModel(c, n, s)),
            DefinitionKind.LoadPattern => Editor("LoadPatternEditor", "Load Pattern", () => new LoadPatternEditorView(), (c, n, s) => new LoadPatternEditorViewModel(c, n, s)),
            DefinitionKind.UniformLoadSet => Editor("LoadSetEditor", "Uniform Load Set", () => new LoadSetEditorView(), (c, n, s) => new LoadSetEditorViewModel(c, n, s)),
            DefinitionKind.LoadCase => Editor("LoadCaseEditor", "Load Case", () => new LoadCaseEditorView(), (c, n, s) => new LoadCaseEditorViewModel(c, n, s), 440),
            DefinitionKind.Combination => Editor("CombinationEditor", "Load Combination", () => new CombinationEditorView(), (c, n, s) => new CombinationEditorViewModel(c, n, s), 460),
            _ => throw new ArgumentOutOfRangeException(nameof(request))
        };
        return create(request.Key, request.Source);
    }

    private static string Size(FormContext c, double value, int power = 1) =>
        $"{c.Units.Format(value, new(0, power))} {c.Units.Symbol(new(0, power))}";

    public static IEnumerable<DefinitionFamily> Every =>
        [Grids, Materials, FrameSections, ShellSections, Links, Diaphragms, Groups, LoadPatterns, LoadSets, LoadCases, Combinations];

    public static DefinitionFamily Grids { get; } = new(DefinitionKind.GridSystem, "Grid systems for drawing.",
        (c, m) => All(m.Definitions.Grids).Select(g => ($"{g.Lines.Count(l => l.Axis == GridAxis.X)} X lines, {g.Lines.Count(l => l.Axis == GridAxis.Y)} Y lines, {g.RotationDegrees:0.###} deg")));

    public static DefinitionFamily Materials { get; } = new(DefinitionKind.Material, "Materials used by sections.",
        (c, m) => m.Definitions.Materials.Select(m => ($"{m.Kind}, E {c.Units.Format(m.E, Dimension.Pressure)} {c.Units.Symbol(Dimension.Pressure)}")));

    public static DefinitionFamily FrameSections { get; } = new(DefinitionKind.FrameSection, "Sections of beams, columns and braces.",
        (c, m) => m.Definitions.FrameSections.Select(s => (s is RectangleSection r
            ? $"Rectangle {Size(c, r.Depth)} deep, {Size(c, r.Width)} wide, {s.Material.Value}" : $"General, {s.Material.Value}")));

    public static DefinitionFamily ShellSections { get; } = new(DefinitionKind.ShellSection, "Sections of slabs, decks and walls.",
        (c, m) => m.Definitions.ShellSections.Select(s => ($"{(s is WallSection ? "Wall" : s is DeckSection ? "Deck" : "Slab")} {Size(c, s.Thickness)}, {s.Modeling}, {s.Material.Value}")));

    public static DefinitionFamily Links { get; } = new(DefinitionKind.LinkProperty, "Linear link properties.",
        (c, m) => All(m.Definitions.LinkProperties).Select(l => ($"{l.Components().Count(k => k > 0)} stiffness values")));

    public static DefinitionFamily Diaphragms { get; } = new(DefinitionKind.Diaphragm, "Floor diaphragms for joints and floors.",
        (c, m) => All(m.Definitions.Diaphragms).Select(d => (d.Rigidity.ToString())));

    public static DefinitionFamily Groups { get; } = new(DefinitionKind.Group, "Named sets of objects.",
        (c, m) => All(m.Definitions.Groups).Select(g => ($"{m.Objects().Count(o => o.Groups.Contains(g.Name))} objects")));

    public static DefinitionFamily LoadPatterns { get; } = new(DefinitionKind.LoadPattern, "Names that loads are assigned to.",
        (c, m) => m.Definitions.LoadPatterns.Select(p => ($"{p.Type}, self-weight {p.SelfWeightMultiplier:0.###}")));

    public static DefinitionFamily LoadSets { get; } = new(DefinitionKind.UniformLoadSet, "Shared area loads that shells refer to by name.",
        (c, m) => All(m.Definitions.LoadSets).Select(x => (string.Join(", ", x.Rows.Select(r =>
            $"{r.Pattern.Value} {c.Units.Format(r.Value, Dimension.Pressure)} {c.Units.Symbol(Dimension.Pressure)}")))));

    public static DefinitionFamily LoadCases { get; } = new(DefinitionKind.LoadCase, "Cases that an analysis can run.",
        (c, m) => All(m.Definitions.Cases).Select(x => (x.Options.GetType().Name.Replace("Options", "") +
            (x.Stiffness.Source == StiffnessSource.PresetPDelta ? ", preset P-Delta" : ""))))
    { Refuse = LoadCaseEditorViewModel.Refuse };

    public static DefinitionFamily Combinations { get; } = new(DefinitionKind.Combination, "Combinations of cases and of other combinations.",
        (c, m) => All(m.Definitions.Combinations).Select(x => ($"{x.Kind}: {string.Join(" + ", x.Terms.Select(t => $"{t.Factor:0.###} {t.Name}"))}")));
}
