using CommunityToolkit.Mvvm.ComponentModel;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>The model tree and the filtered object list.</summary>
internal sealed class ModelExplorerViewModel(Action<ObjectId> choose) : ObservableObject
{
    private string filter = "";
    private ModelRow? selected;
    private ExplorerTab tab;

    public IReadOnlyDictionary<ObjectId, double> Lengths { get; private set; } = new Dictionary<ObjectId, double>();
    public ModelRow[] Rows { get; private set; } = [];
    public ModelRow[] Shown { get; private set; } = [];
    public TreeNode[] Roots { get; private set; } = [];

    public int TabIndex
    {
        get => (int)tab;
        set
        {
            if (value >= 0) Open((ExplorerTab)value);
        }
    }

    public string Filter
    {
        get => filter;
        set
        {
            if (SetProperty(ref filter, value)) ApplyFilter();
        }
    }

    /// <summary>Follows the selection. A pick in the list selects the object.</summary>
    public ModelRow? Selected
    {
        get => selected;
        set
        {
            // The list clears its choice when its items are replaced. That is not a choice of the user.
            if (value == null || value == selected) return;
            choose(value.Item.Id);
        }
    }

    public void Open(ExplorerTab page)
    {
        tab = page;
        OnPropertyChanged(nameof(TabIndex));
    }

    public void Choose(ObjectId id) => choose(id);

    public ModelRow? Find(ObjectId? id) => Rows.FirstOrDefault(r => r.Item.Id == id);

    public void Show(ModelRow? row)
    {
        if (row != null && !Shown.Contains(row)) Filter = "";
        selected = row;
        OnPropertyChanged(nameof(Selected));
    }

    public async Task Refresh(PhysicalModel model, string name, CancellationToken token)
    {
        var open = Roots.SelectMany(Flat).Where(n => n.IsExpanded).Select(n => n.Key).ToHashSet();
        if (open.Count == 0) open = ["Model", "Objects"];
        (Rows, Lengths, Roots) = await Task.Run(() =>
        {
            var (rows, lengths) = Read(model, token);
            var roots = Tree(model, name, rows);
            foreach (var node in roots.SelectMany(Flat)) node.IsExpanded = open.Contains(node.Key);
            return (rows, lengths, roots);
        }, token);
        filter = "";
        ApplyFilter();
        OnPropertyChanged(nameof(Filter));
        OnPropertyChanged(nameof(Roots));
    }

    /// <summary>Opens the tree at one branch.</summary>
    public void Reveal(string key)
    {
        Open(ExplorerTab.Model);
        bool Walk(TreeNode node)
        {
            bool found = node.Key == key;
            if (!found && !node.Children.Any(Walk)) return false;
            node.IsExpanded = true;
            if (found) node.IsSelected = true;
            return true;
        }
        _ = Roots.Any(Walk);
    }

    private void ApplyFilter()
    {
        Shown = [.. Rows.Where(r => r.Caption.Contains(filter, StringComparison.CurrentCultureIgnoreCase))];
        OnPropertyChanged(nameof(Shown));
        OnPropertyChanged(nameof(Selected));
    }

    private static IEnumerable<TreeNode> Flat(TreeNode node) => node.Children.SelectMany(Flat).Prepend(node);

    private static (ModelRow[] Rows, Dictionary<ObjectId, double> Lengths) Read(PhysicalModel model, CancellationToken token)
    {
        var points = model.Points.ToDictionary(p => p.Id);
        var stories = model.Definitions.Stories.ToDictionary(s => s.Id, s => model.Definitions.NameOf(s.Id));
        var rows = new List<ModelRow>();
        var lengths = new Dictionary<ObjectId, double>();
        foreach (var frame in model.Frames)
        {
            token.ThrowIfCancellationRequested();
            lengths.Add(frame.Id, frame.Length(points));
            rows.Add(new(frame, frame.Role(points).ToString(), stories[frame.Story]));
        }
        rows.AddRange(model.Areas.Select(a => new ModelRow(a, a.Role.ToString(), stories[a.Story])));
        rows.AddRange(model.Points.Select(p => new ModelRow(p, "Point", stories[p.Story])));
        return ([.. rows], lengths);
    }

    private static TreeNode[] Tree(PhysicalModel model, string name, ModelRow[] rows)
    {
        var d = model.Definitions;
        TreeNode Leaf(string text) => new(text, text);
        TreeNode Branch(string key, string glyph, IEnumerable<TreeNode> children, string? title = null) => new(key, title ?? key, glyph) { Children = [.. children] };
        var byKind = rows.ToLookup(r => r.Kind);
        TreeNode Kind(string kind) => Branch(kind, "\uE8FD", byKind[kind].Select(r => new TreeNode(r.Item.Id.Value.ToString(), r.Caption, null, r.Item.Id)),
            $"{kind}s ({byKind[kind].Count()})");
        var kinds = new[] { "Point", "Beam", "Column", "Brace", "Floor", "Wall" }.Concat(rows.Select(r => r.Kind)).Distinct();
        return
        [
            Branch("Model", "\uE81E",
            [
                Branch("Project", "\uE8A5", [Leaf(name), Leaf("Units   m, N, kg")]),
                Branch("Structure layout", "\uE80A", d.Stories.OrderByDescending(s => s.Elevation).Select(s => Leaf($"{d.NameOf(s.Id)}    {s.Elevation:G6} m"))),
                Branch("Properties", "\uE90F",
                [
                    Branch("Materials", "\uE8A1", d.Materials.Select(x => Leaf(d.NameOf(x.Id)))),
                    Branch("Frame sections", "\uE8A1", d.FrameSections.Select(x => Leaf(d.NameOf(x.Id)))),
                    Branch("Area sections", "\uE8A1", d.ShellSections.Select(x => Leaf(d.NameOf(x.Id))))
                ]),
                Branch("Objects", "\uE8EC", kinds.Select(Kind), $"{(model.Imported == null ? "Structural objects" : "Objects and mesh points")} ({rows.Length})"),
                Branch("Load patterns", "\uE896", d.LoadPatterns.Select(x => Leaf(d.NameOf(x.Id)))),
                Branch("Mass source", "\uE7B8", [Leaf(d.MassSource.Name)])
            ])
        ];
    }
}
