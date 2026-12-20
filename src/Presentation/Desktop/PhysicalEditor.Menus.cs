using Structural.Hosts.Viewport;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private static readonly string[] ToolShapes =
    [
        "M4,2 L4,20 9,15 13,22 16,20 12,13 20,13 Z", "M12,1 V7 M12,17 V23 M1,12 H7 M17,12 H23 M9,9 H15 V15 H9 Z",
        "M5,18 L18,5 M2,16 H7 V21 H2 Z M16,2 H21 V7 H16 Z", "M6,3 H18 V6 H14 V18 H18 V21 H6 V18 H10 V6 H6 Z",
        "M2,14 L9,5 22,9 15,19 Z M6,15 L13,6 M10,17 L17,8", "M3,6 L20,2 V17 L3,22 Z M8,5 V20 M15,4 V18"
    ];

    private const string DrawingHelp =
        "Choose a tool on the left and a level above the view.\n\n" +
        "Point and Column use one click. Frame and Wall use two endpoints. Floor uses two opposite corners. " +
        "Columns and walls rise one level. The pencil opens precise coordinate and point-ID tools.\n\n" +
        "Esc returns to selection. Click a member to edit its properties. Assign supports before analysis.";

    private Button Tool(Panel host, string label, ICommand command, object content)
    {
        var button = new Button { Style = (Style)FindResource("ToolKey"), ToolTip = label, Command = command, Content = content };
        AutomationProperties.SetName(button, label);
        AutomationProperties.SetAutomationId(button, "Editor." + label.Replace(" ", ""));
        ToolTipService.SetShowOnDisabled(button, true);
        host.Children.Add(button);
        return button;
    }

    private static TextBlock Glyph(string text, double size = 16) =>
        new() { FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("IconFont"), FontSize = size, Text = text };

    private System.Windows.Shapes.Path Shape(string data, double size, bool filled = false)
    {
        var shape = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data), StrokeThickness = 1.5, Width = size, Height = size, Stretch = Stretch.Uniform,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        };
        shape.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Ink");
        if (filled) shape.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "FocusLine");
        return shape;
    }

    private Border Rule(bool vertical) => new()
    {
        Background = (Brush)FindResource("Rule"), Width = vertical ? 1 : 24, Height = vertical ? 22 : 1, Margin = new(4)
    };

    private void ConfigureMenus()
    {
        var menu = new MenuBuilder(this, editor.Operation);
        var roots = new Dictionary<string, MenuItem>();
        foreach (var (key, title) in new[] { ("File", "_File"), ("Edit", "_Edit"), ("View", "_View"), ("Define", "De_fine"), ("Draw", "_Draw"), ("Select", "_Select"),
            ("Assign", "Assi_gn"), ("Analyze", "_Analyze"), ("Display", "Dis_play"), ("Design", "Des_ign"), ("Detailing", "Detai_ling"), ("Options", "_Options"), ("Tools", "_Tools"), ("Help", "_Help") })
        {
            var root = new MenuItem { Header = title };
            MainMenu.Items.Add(root);
            roots.Add(key, root);
        }
        // A command with a button and a menu item, so both show the same state.
        void Both(Panel host, string parent, string title, string label, ICommand command, string glyph, string shortcut = "")
        {
            Tool(host, label, command, Glyph(glyph));
            menu.Add(roots[parent], title, command, shortcut, Glyph(glyph, 14));
        }
        FileMenu(menu, roots["File"], Both);
        EditMenu(menu, roots["Edit"], Both);
        ViewMenu(menu, roots["View"], Both);
        DrawMenu(menu, roots["Draw"]);
        OtherMenus(menu, roots, Both);
        foreach (var form in FormRegistry.All)
        {
            var path = form.Menu.Split('/');
            var parent = path.Skip(1).Aggregate(roots[path[0]], MenuBuilder.Submenu);
            menu.Add(parent, form.Title + "...", () => dialogs.Open(form), form.Shortcut);
        }
    }

    private delegate void Shared(Panel host, string parent, string title, string label, ICommand command, string glyph, string shortcut = "");

    private void FileMenu(MenuBuilder menu, MenuItem file, Shared both)
    {
        var files = editor.Files;
        var document = editor.Document;
        both(Tools, "File", "New Model...", "New", files.NewCommand, "\uE8A5", "Ctrl+N");
        both(Tools, "File", "Open...", "Open", files.OpenCommand, "\uE8E5", "Ctrl+O");
        menu.Add(file, "Close", Close);
        file.Items.Add(new Separator());
        both(Tools, "File", "Save", "Save", document.SaveCommand, "\uE74E", "Ctrl+S");
        both(Tools, "File", "Save As...", "Save as", document.SaveAsCommand, "\uE792", "Ctrl+Shift+S");
        Tools.Children.Add(Rule(true));
        file.Items.Add(new Separator());
        menu.Add(file, "Import ETABS text...", files.ImportCommand);
        menu.Add(file, "Export ETABS text...", files.ExportCommand);
        file.Items.Add(new Separator());
        var examples = MenuBuilder.Submenu(file, "Examples");
        menu.Add(examples, "Three-story building", files.BuildingExampleCommand);
        menu.Add(examples, "Space truss", files.TrussExampleCommand);
        menu.Add(file, "Building Study (read only)...", files.StudyCommand);
        menu.Add(file, "Capture Picture...", CaptureDrawing);
        menu.Add(file, "Project Information", () => editor.Explorer.Reveal("Project"));
    }

    private void EditMenu(MenuBuilder menu, MenuItem edit, Shared both)
    {
        both(Tools, "Edit", "Undo", "Undo", editor.Document.UndoCommand, "\uE7A7", "Ctrl+Z");
        both(Tools, "Edit", "Redo", "Redo", editor.Document.RedoCommand, "\uE7A6", "Ctrl+Y");
        both(Tools, "Edit", "Delete", "Delete", editor.Selection.DeleteCommand, "\uE74D", "Delete");
        Tools.Children.Add(Rule(true));
        edit.Items.Add(new Separator());
        menu.Add(edit, "Find object...", FindObject, "Ctrl+F");
    }

    private void FindObject()
    {
        editor.Explorer.Open(ExplorerTab.Objects);
        // The page shows after this call, so the focus follows later.
        Dispatcher.BeginInvoke(() => Filter.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void Zoom(int delta)
    {
        viewport.Camera.Wheel(delta);
        viewport.InvalidateVisual();
    }

    private void ViewMenu(MenuBuilder menu, MenuItem view, Shared both)
    {
        both(Tools, "View", "Zoom in", "Zoom in", menu.Command(() => Zoom(120)), "\uE8A3");
        both(Tools, "View", "Zoom out", "Zoom out", menu.Command(() => Zoom(-120)), "\uE71F");
        both(Tools, "View", "Fit model", "Fit", menu.Command(() => Project(viewport.Camera.Plan)), "\uE9A6");
        Tools.Children.Add(Rule(true));
        foreach (var (title, plan) in new[] { ("Plan view", true), ("3D view", false) })
        {
            var command = menu.Command(() => Project(plan));
            views.Add(Tool(Views, title, command, title));
            menu.Add(view, title, command);
        }
        menu.Add(view, "Model Explorer", () => editor.Explorer.Open(ExplorerTab.Model));
        menu.Add(view, "Properties", () => editor.Explorer.Open(ExplorerTab.Properties));
    }

    private void DrawMenu(MenuBuilder menu, MenuItem draw)
    {
        var drawing = editor.Drawing;
        for (int i = 0; i < drawing.Tools.Count; i++)
        {
            int mode = i;
            string label = drawing.Tools[i];
            var command = menu.Command(() =>
            {
                drawing.ToolIndex = mode;
                if (mode == 0) SelectAgain();
                viewport.Focus();
            });
            var button = Tool(Rail, label, command, Shape(ToolShapes[i], 20, i == 0));
            button.SetResourceReference(HeightProperty, "ToolbarHeight");
            button.Margin = new(0, 1, 0, 1);
            button.Padding = new(4);
            if (i != 0) button.SetBinding(IsEnabledProperty, "Drawing.CanDraw");
            button.ToolTip = i == 0 ? "Select and edit (Esc)" : $"Draw {label.ToLowerInvariant()} on plan";
            drawingButtons.Add(button);
            var item = menu.Add(draw, i == 0 ? "Select Object" : "Draw " + label, command, icon: Shape(ToolShapes[i], 15));
            if (i != 0) item.SetBinding(IsEnabledProperty, "Drawing.CanDraw");
            if (i == 0) Rail.Children.Add(Rule(false));
        }
        Rail.Children.Add(Rule(false));
        var precise = MenuBuilder.Submenu(draw, "By coordinates or point ID");
        precise.SetBinding(IsEnabledProperty, "Drawing.CanDraw");
        var popup = new ContextMenu { Placement = PlacementMode.Right };
        foreach (var kind in new[] { "Point", "Frame", "Floor", "Wall" })
        {
            menu.Add(precise, kind + "...", () => editor.BeginDraw(kind));
            menu.Add(popup, kind + "...", () => editor.BeginDraw(kind));
        }
        var pencil = Tool(Rail, "Draw by coordinates or ID", menu.Command(() => popup.IsOpen = true), Glyph("\uE70F"));
        pencil.SetBinding(IsEnabledProperty, "Drawing.CanDraw");
        popup.DataContext = editor;
        popup.SetBinding(IsEnabledProperty, "Drawing.CanDraw");
        pencil.ContextMenu = popup;
        popup.PlacementTarget = pencil;
        draw.Items.Add(new Separator());
        MenuBuilder.Pending(draw, "Draw Links", "Draw Tendons", "Draw Slab Rebar", "Draw Design Strips");
        menu.Add(draw, "Snap Options", () => GridSnap.IsDropDownOpen = true).SetBinding(IsEnabledProperty, "Drawing.CanDraw");
        menu.Add(draw, "Working Level", () => ActiveLevel.IsDropDownOpen = true);
    }

    private void OtherMenus(MenuBuilder menu, Dictionary<string, MenuItem> roots, Shared both)
    {
        var explorer = editor.Explorer;
        var analysis = editor.Analysis;
        menu.Add(roots["Define"], "Show Stories in Explorer", () => explorer.Reveal("Structure layout"));
        MenuBuilder.Pending(roots["Define"], "Spring Properties");
        roots["Define"].Items.Add(new Separator());
        menu.Add(roots["Select"], "Select Object", drawingButtons[0].Command, "Ctrl+Q");
        menu.Add(roots["Select"], "Find object...", FindObject);
        menu.Add(roots["Select"], "All", editor.Selection.AllCommand);
        menu.Add(roots["Select"], "Clear Selection", editor.Selection.ClearCommand);
        menu.Add(roots["Select"], "Extend Down the Stack", editor.Selection.StackCommand);
        var info = menu.Add(roots["Assign"], "Frame Information...", () => editor.Inspect(editor.Selection.Current!.Id));
        info.SetBinding(IsEnabledProperty, "Selection.IsFrame");
        menu.Add(roots["Assign"], "Selected Object Properties", () => explorer.Open(ExplorerTab.Properties));
        menu.Add(roots["Analyze"], "Check Model...", analysis.CheckCommand);
        menu.Add(roots["Analyze"], "Mesh Report...", analysis.MeshReportCommand);
        menu.Add(roots["Analyze"], "Select Case to Run", () => CaseList.IsDropDownOpen = true);
        roots["Analyze"].Items.Add(new Separator());
        var run = Tool(AnalysisTools, "Run", analysis.RunCommand, Glyph("\uE768"));
        run.SetBinding(ToolTipProperty, "Analysis.RunHint");
        menu.Add(roots["Analyze"], "Run Analysis", analysis.RunCommand, "F5", Glyph("\uE768", 14));
        both(AnalysisTools, "Display", "Analysis results", "Results", analysis.ResultsCommand, "\uE9D2");
        both(AnalysisTools, "Display", "Result Tables...", "Result tables", analysis.TablesCommand, "\uE9F9", "Shift+F12");
        var unlock = Tool(AnalysisTools, "Unlock", analysis.UnlockCommand, Glyph("\uE72E"));
        unlock.ToolTip = "The model is locked by its results. Unlock it to edit.";
        unlock.SetBinding(VisibilityProperty, new System.Windows.Data.Binding("Analysis.IsLocked") { Converter = (System.Windows.Data.IValueConverter)FindResource("Shown") });
        DisplayMenu(menu, roots["Display"]);
        MenuBuilder.Pending(roots["Design"], "Steel Frame Design", "Concrete Frame Design", "Composite Beam Design", "Shear Wall Design", "Concrete Slab Design");
        MenuBuilder.Pending(roots["Detailing"], "Bar Selection and Curtailment", "Concrete Detailing", "Steel Detailing", "Drawing Management");
        OptionsMenu(menu, roots["Options"]);
        menu.Add(roots["Tools"], "Capture Drawing...", CaptureDrawing);
        menu.Add(roots["Tools"], "Fit Model", () => Project(viewport.Camera.Plan));
        menu.Add(roots["Help"], "Drawing instructions", () => new ReportWindow(this, "Plan drawing", DrawingHelp).ShowDialog());
    }

    private void DisplayMenu(MenuBuilder menu, MenuItem display)
    {
        menu.Add(display, "Undeformed Shape", () => Project(viewport.Camera.Plan), "F4");
        menu.Add(display, "Object List", () => editor.Explorer.Open(ExplorerTab.Objects), "Ctrl+T");
        menu.Toggle(display, "One Story in Plan", editor.Drawing.SingleLevel, value => editor.Drawing.SingleLevel = value);
        menu.Toggle(display, "Frame Lengths in Plan", false, value =>
        {
            viewport.ShowDimensions = value;
            if (value && !viewport.Camera.Plan) Project(true);
            viewport.InvalidateVisual();
        });
        menu.Toggle(display, "Show Joint Markers", true, value =>
        {
            viewport.ShowJoints = value;
            viewport.InvalidateVisual();
        });
        menu.Choice(display, "Color By", [("Object Type", ColorMode.ObjectType), ("Section", ColorMode.Section), ("Material", ColorMode.Material),
            ("Story", ColorMode.Story), ("Group", ColorMode.Group)], ColorMode.ObjectType, mode => viewport.ColorBy = mode);
    }

    private void OptionsMenu(MenuBuilder menu, MenuItem options)
    {
        menu.Choice(options, "Display Units for Forms", UnitDisplayService.Sets.Select(s => (s.Title, s)), editor.Units.Current, set => editor.Units.Current = set);
        menu.Choice(options, "Theme", new[] { ("Light", "Light"), ("Dark", "Dark"), ("System", "System") },
            ThemePreference.Mode, ThemePreference.Change, () => ThemePreference.Mode);
        menu.Toggle(options, "Show Grid", true, value =>
        {
            viewport.ShowGrid = value;
            viewport.InvalidateVisual();
        });
        menu.Toggle(options, "Show Model Explorer", true, ShowExplorer);
        menu.Choice(options, "Dock Model Explorer", new[] { ("Left", false), ("Right", true) }, false, DockExplorer);
    }

    private GridLength explorerSize;

    internal void ShowExplorer(bool visible)
    {
        if (visible == (ExplorerPane.Visibility == Visibility.Visible)) return;
        if (!visible) explorerSize = ExplorerWidth.Width;
        ExplorerWidth.MinWidth = visible ? (double)FindResource("ExplorerMinimum") : 0;
        ExplorerWidth.Width = visible ? explorerSize : new GridLength(0);
        Body.ColumnDefinitions[2].Width = visible ? (GridLength)FindResource("SplitterWidth") : new GridLength(0);
        ExplorerPane.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        Splitter.Visibility = ExplorerPane.Visibility;
    }

    internal void DockExplorer(bool right)
    {
        var columns = Body.ColumnDefinitions;
        int target = right ? 3 : 1;
        if (Grid.GetColumn(ExplorerPane) == target) return;
        var scene = columns[Grid.GetColumn(ScenePane)];
        columns.Remove(ExplorerWidth);
        columns.Remove(scene);
        columns.Insert(1, right ? scene : ExplorerWidth);
        columns.Add(right ? ExplorerWidth : scene);
        Grid.SetColumn(ExplorerPane, target);
        Grid.SetColumn(ScenePane, right ? 1 : 3);
    }

    private void CaptureDrawing()
    {
        if (new EditorWindows(this).AskSave("PNG image|*.png", ".png") is not { } path) return;
        var dpi = VisualTreeHelper.GetDpi(viewport);
        var image = new RenderTargetBitmap((int)Math.Ceiling(viewport.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(viewport.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        image.Render(viewport);
        image.Freeze();
        _ = editor.Operation.Run(async token =>
        {
            await Task.Run(() =>
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = System.IO.File.Create(path);
                encoder.Save(stream);
            }, token);
            editor.Operation.Status = "Saved " + path;
        });
    }
}
