using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
namespace Structural.Hosts.Desktop;

public sealed partial class BuildingWindow : Window
{
    readonly Canvas plot = new() { ClipToBounds = true };
    readonly Study study;
    readonly DataGrid modes = new() { AutoGenerateColumns = true, IsReadOnly = true, CanUserSortColumns = false, SelectionMode = DataGridSelectionMode.Single, HeadersVisibility = DataGridHeadersVisibility.Column };
    readonly TextBlock caption = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new(16) };
    public BuildingWindow(Study analysis, string name)
    {
        study = analysis;
        SetResourceReference(BackgroundProperty, "ApplicationBackgroundBrush");
        SetResourceReference(ForegroundProperty, "TextFillColorPrimaryBrush");
        var r = study.Result;
        Width = 1160;
        Height = 710;
        MinWidth = 850;
        MinHeight = 520;
        Title = "mStructural   /   " + name;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var root = new DockPanel { Margin = new(18) };
        Content = root;
        void Place(UIElement item, Dock side)
        {
            DockPanel.SetDock(item, side);
            root.Children.Add(item);
        }
        Place(new TextBlock { Text = name + "    /    " + (study.StoryPDelta ? "Mass-based P-Delta" : study.LoadPDelta ? "P-Delta from loads" : "Linear elastic"), FontSize = 21, FontWeight = FontWeights.SemiBold }, Dock.Top);
        Place(new TextBlock { Text = $"{study.Model.Nodes.Length} joints     ·     {study.Model.Frames.Length} frames     ·     {(study.Model.Quads.IsDefaultOrEmpty ? $"{study.Model.Panels.Length} triangles" : $"{study.Model.Quads.Length} quads")}     ·     {r.MassKg.Sum():N2} kg     ·     Base FZ   {r.Base[2] / 1000:N3} kN", Margin = new(0, 6, 0, 18) }, Dock.Top);
        if (study.Model.Input is { } prepared)
            Place(new TextBlock { Text = $"Resolved model   /   {prepared.Objects.Length:N0} physical objects    /    {prepared.Equations.Count(x => x >= 0):N0} equations    /    Diagonal correction {prepared.DiagonalRatio:G3}", Margin = new(0, 0, 0, 8) }, Dock.Top);
        var body = new Grid();
        body.ColumnDefinitions.Add(new()
        {
            Width = new(2, GridUnitType.Star)
        });
        body.ColumnDefinitions.Add(new()
        {
            Width = new(3, GridUnitType.Star)
        });
        root.Children.Add(body);
        var diagram = new DockPanel { Margin = new(0, 0, 18, 0) };
        body.Children.Add(diagram);
        DockPanel.SetDock(caption, Dock.Top);
        diagram.Children.Add(caption);

        DockPanel.SetDock(note, Dock.Bottom);
        diagram.Children.Add(note);
        diagram.Children.Add(plot);
        var tables = new Grid();
        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "Analysis", Content = tables });
        tabs.Items.Add(memberTab);
        Grid.SetColumn(tabs, 1);
        body.Children.Add(tabs);
        SetupMembers();
        tabs.SelectionChanged += (_, e) => { if (e.Source == tabs) Draw(); };
        tables.RowDefinitions.Add(new()
        {
            Height = new GridLength(1.22, GridUnitType.Star)
        });
        tables.RowDefinitions.Add(new());
        void Table(string title, DataGrid grid, int index)
        {
            var area = new DockPanel();
            Grid.SetRow(area, index);
            tables.Children.Add(area);
            var label = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new(0, 8, 0, 10) };
            DockPanel.SetDock(label, Dock.Top);
            area.Children.Add(label);
            grid.HorizontalAlignment = HorizontalAlignment.Stretch;
            grid.ColumnWidth = new DataGridLength(1, DataGridLengthUnitType.Star);
            grid.AutoGeneratingColumn += (_, e) => e.Column.Header = e.PropertyName.Replace("_pct", " (%)");
            grid.MinColumnWidth = 92;
            grid.GridLinesVisibility = DataGridGridLinesVisibility.Horizontal;
            area.Children.Add(grid);
        }
        if (r.Modes.Length == 0)
        {
            tables.RowDefinitions[0].Height = new GridLength(0);
        }
        Table($"Participating mass    /    UX {r.Modes.Sum(m => m.Participation[0]):F2}%      UY {r.Modes.Sum(m => m.Participation[1]):F2}%      RZ {r.Modes.Sum(m => m.Participation[2]):F2}%", modes, 0);
        modes.ItemsSource = r.Modes.Select((m, i) => new { Mode = i + 1, Seconds = m.Period.ToString("F7"), Hz = (1 / m.Period).ToString("F3"), UX_pct = m.Participation[0].ToString("F4"), UY_pct = m.Participation[1].ToString("F4"), RZ_pct = m.Participation[2].ToString("F4") }).ToList();
        var reactions = new DataGrid { IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        System.Windows.Automation.AutomationProperties.SetAutomationId(reactions, "Results.Reactions");
        Table("Support reactions   /   kN and kN·m", reactions, 1);
        string Format(double x) => (x / 1000).ToString("F6");
        reactions.ItemsSource = study.Model.Nodes.Select((node, i) => (node, i)).Where(t => t.node.Restraints != 0).Select(t => new { Joint = t.node.Point + " / " + t.node.Story, FX = Format(r.Reactions[t.i * 6]), FY = Format(r.Reactions[t.i * 6 + 1]), FZ = Format(r.Reactions[t.i * 6 + 2]), MX = Format(r.Reactions[t.i * 6 + 3]), MY = Format(r.Reactions[t.i * 6 + 4]), MZ = Format(r.Reactions[t.i * 6 + 5]) }).ToList();
        System.Windows.Automation.AutomationProperties.SetAutomationId(modes, "Results.Modes");
        System.Windows.Automation.AutomationProperties.SetAutomationId(plot, "Results.Plot");
        plot.SizeChanged += (_, _) => Draw();
        modes.SelectionChanged += (_, _) => Draw();
        modes.SelectedIndex = 0;
    }
    void Draw()
    {
        if (plot.ActualWidth < 2 || plot.ActualHeight < 2)
        {
            return;
        }
        plot.Children.Clear();
        int index = modes.SelectedIndex;
        var mode = index < 0 ? null : study.Result.Modes[index];
        var displacement = mode?.Shape ?? study.Result.U;
        caption.Text = mode == null ? "Displacement" : $"Mode {index + 1}     /     {mode.Period:F6} s";
        var model = study.Model;
        Point Project(V3 p) => new(.85 * p.X - .55 * p.Y, .24 * p.X + .37 * p.Y - p.Z);
        var pts = model.Nodes.Select(j => Project(j.Position)).ToArray();
        var box = Rect.Empty;
        foreach (var p in pts)
            box.Union(p);
        double scale = .74 * Math.Min(plot.ActualWidth / Math.Max(box.Width, .001), plot.ActualHeight / Math.Max(box.Height, .001));
        var offset = new Point(plot.ActualWidth / 2, plot.ActualHeight / 2) - (box.TopLeft + (box.BottomRight - box.TopLeft) * .5);
        var center = new Point(plot.ActualWidth / 2, plot.ActualHeight / 2);
        if (memberTab.IsSelected)
        {
            DrawMembers(i => center + (pts[i] + offset - center) * scale);
            return;
        }
        note.Text = mode == null ? "Solid   Original      /      Dashed   Amplified displacement"
            : "Solid   Original      /      Dashed   Amplified mode";
        var shift = Enumerable.Range(0, pts.Length).Select(i => (Vector)Project(new(displacement[6 * i], displacement[6 * i + 1], displacement[6 * i + 2]))).ToArray();
        double amp = plot.ActualWidth * .09 / Math.Max(1e-30, shift.Max(v => v.Length));
        Point At(int i, bool moved = false) => center + (pts[i] + offset - center) * scale + (moved ? shift[i] * amp : default);
        Brush BrushFor(string name) => (Brush)FindResource(name);
        if (pts.Length > 500)
        {
            // Batch thousands of mesh edges into two drawings instead of creating controls per element.
            foreach (bool moved in new[] { false, true })
            {
                var edges = new StreamGeometry();
                using (var ctx = edges.Open())
                {
                    void Edge(int i, int j)
                    {
                        ctx.BeginFigure(At(i, moved), false, false);
                        ctx.LineTo(At(j, moved), true, false);
                    }
                    foreach (var f in model.Frames)
                        Edge(f.I, f.J);
                    if (!moved)
                    foreach (var triangle in model.Panels)
                    {
                        Edge(triangle.I, triangle.J);
                        Edge(triangle.J, triangle.K);
                        Edge(triangle.K, triangle.I);
                    }
                    if (!moved)
                    foreach (var quad in model.Quads)
                    {
                        Edge(quad.I, quad.J);
                        Edge(quad.J, quad.K);
                        Edge(quad.K, quad.L);
                        Edge(quad.L, quad.I);
                    }
                }
                edges.Freeze();
                var path = new System.Windows.Shapes.Path { Data = edges, Stroke = BrushFor(moved ? "Selected" : "Member"), StrokeThickness = moved ? .75 : .45, Opacity = moved ? .8 : .55 };
                if (moved)
                    path.StrokeDashArray = [5, 2];
                plot.Children.Add(path);
            }
            return;
        }
        foreach (var p in model.Panels)
            plot.Children.Add(new System.Windows.Shapes.Polygon { Points = [At(p.I), At(p.J), At(p.K)], Fill = BrushFor("Member"), Opacity = .23 });
        foreach (var q in model.Quads)
            plot.Children.Add(new System.Windows.Shapes.Polygon { Points = [At(q.I), At(q.J), At(q.K), At(q.L)], Fill = BrushFor("Member"), Opacity = .23 });
        foreach (bool moved in new[] { false, true })
        foreach (var f in model.Frames)
        {
            var a = At(f.I, moved);
            var b = At(f.J, moved);
            var line = new System.Windows.Shapes.Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = BrushFor(moved ? "Selected" : "Member"), StrokeThickness = moved ? 2 : 3 };
            if (moved)
                line.StrokeDashArray = [4, 2];
            plot.Children.Add(line);
        }
        for (int i = 0; i < pts.Length; i++)
        if (model.Nodes[i].Restraints != 0)
        {
            var p = At(i);
            var label = new TextBlock { Text = "▲ " + model.Nodes[i].Point, Foreground = BrushFor("Support") };
            Canvas.SetLeft(label, p.X - 7);
            Canvas.SetTop(label, p.Y);
            plot.Children.Add(label);
        }
    }
}
