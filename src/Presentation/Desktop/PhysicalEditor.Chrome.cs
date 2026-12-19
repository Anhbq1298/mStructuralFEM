using Structural.Application.Sessions;
using Structural.Core.Domain;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private readonly List<Button> drawingButtons = [];
    private readonly List<Button> views = [];

    private void ConfigurePalette(bool dark)
    {
        if (!dark) return;
        foreach (var (key, color) in new[] { ("Chrome", "#292F39"), ("Pane", "#20242C"),
            ("Rule", "#444D5B"), ("Ink", "#DDE8F8"), ("Hover", "#38485C"),
            ("Chosen", "#244C76"), ("FocusLine", "#75B9FF") })
        {
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
    }

    private Button Tool(Panel host, string label, Action action, string? glyph = null)
    {
        var button = new Button
        {
            Style = (Style)FindResource("ToolKey"),
            ToolTip = label,
            Content = glyph == null ? label : new TextBlock
            {
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 16, Text = glyph
            }
        };
        AutomationProperties.SetName(button, label);
        AutomationProperties.SetAutomationId(button, "Editor." + label.Replace(" ", ""));
        button.Click += (_, _) => Guard(action);
        host.Children.Add(button);
        return button;
    }

    private void Mark(Button button, bool active)
    {
        button.Background = active ? (Brush)FindResource("Chosen") : Brushes.Transparent;
        button.BorderBrush = active ? (Brush)FindResource("FocusLine") : Brushes.Transparent;
        AutomationProperties.SetItemStatus(button, active ? "Selected" : "");
    }

    private void UpdateTools()
    {
        for (int i = 0; i < drawingButtons.Count; i++)
        {
            Mark(drawingButtons[i], i == Math.Max(0, DrawMode.SelectedIndex));
        }
        for (int i = 0; i < views.Count; i++)
        {
            Mark(views[i], viewport.Camera.Plan == (i == 0));
        }
    }

    private void ConfigureChrome()
    {
        MenuItem Menu(string name)
        {
            var menu = new MenuItem { Header = name };
            MainMenu.Items.Add(menu);
            return menu;
        }
        void Link(MenuItem parent, string name, Button tool, string shortcut = "")
        {
            var item = new MenuItem { Header = name, InputGestureText = shortcut };
            if (tool.Content is TextBlock icon)
            {
                item.Icon = new TextBlock { FontFamily = icon.FontFamily, Text = icon.Text, FontSize = 14 };
            }
            else if (tool.Content is System.Windows.Shapes.Path path)
            {
                item.Icon = new System.Windows.Shapes.Path { Data = path.Data, Stroke = path.Stroke, StrokeThickness = 1.4,
                    Width = 15, Height = 15, Stretch = Stretch.Uniform };
            }
            if (!string.IsNullOrEmpty(shortcut) && shortcut != "Delete" && shortcut != "Ctrl+Z" && shortcut != "Ctrl+Y")
            {
                var gesture = (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(shortcut)!;
                InputBindings.Add(new KeyBinding(new CommunityToolkit.Mvvm.Input.RelayCommand(() =>
                {
                    if (tool.IsEnabled && operation == null) tool.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }), gesture));
            }
            item.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding("IsEnabled") { Source = tool });
            item.Click += (_, _) => tool.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            parent.Items.Add(item);
        }
        void Command(MenuItem parent, string name, Action action)
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => Guard(action);
            parent.Items.Add(item);
        }
        Border Rule(bool vertical) => new()
        {
            Background = (Brush)FindResource("Rule"),
            Width = vertical ? 1 : 24, Height = vertical ? 22 : 1, Margin = new(4)
        };
        var file = Menu("_File");
        var edit = Menu("_Edit");
        var view = Menu("_View");
        var define = Menu("De_fine");
        var draw = Menu("_Draw");
        var select = Menu("_Select");
        var assign = Menu("Assi_gn");
        var analyze = Menu("_Analyze");
        var display = Menu("Dis_play");
        var design = Menu("Des_ign");
        var detailing = Menu("Detai_ling");
        var options = Menu("_Options");
        var tools = Menu("_Tools");
        var help = Menu("_Help");
        var files = new StackPanel { Orientation = Orientation.Horizontal };
        Tools.Children.Insert(0, files);
        Link(file, "New Model...", Tool(files, "New", NewDocument, "\uE8A5"), "Ctrl+N");
        Link(file, "Open...", Tool(files, "Open", OpenDocument, "\uE8E5"), "Ctrl+O");
        Command(file, "Close", Close);
        file.Items.Add(new Separator());
        Link(file, "Save", Tool(files, "Save", Save, "\uE74E"), "Ctrl+S");
        Link(file, "Save As...", Tool(files, "Save as", SaveAs, "\uE792"), "Ctrl+Shift+S");
        file.Items.Add(new Separator());
        Command(file, "Import ETABS text...", ImportText);
        Command(file, "Export ETABS text...", ExportText);
        file.Items.Add(new Separator());
        files.Children.Add(Rule(true));
        var examples = new MenuItem { Header = "Examples" };
        file.Items.Add(examples);
        Command(examples, "Three-story building", () => OpenFile(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
        Command(examples, "Space truss", () => new PhysicalEditor(new Session(TrussModel.Example()) { LockAfterAnalysis = true }, "Space truss", solver).Show());
        Command(file, "Building Study (read only)...", OpenStudy);
        Link(edit, "Undo", undo, "Ctrl+Z");
        Link(edit, "Redo", redo, "Ctrl+Y");
        Link(edit, "Delete", remove, "Delete");
        Tools.Children.Add(Rule(true));
        void Zoom(int delta)
        {
            viewport.Camera.Wheel(delta);
            viewport.InvalidateVisual();
        }
        Link(view, "Zoom in", Tool(Tools, "Zoom in", () => Zoom(120), "\uE8A3"));
        Link(view, "Zoom out", Tool(Tools, "Zoom out", () => Zoom(-120), "\uE71F"));
        Link(view, "Fit model", Tool(Tools, "Fit", () => Project(viewport.Camera.Plan), "\uE9A6"));
        Tools.Children.Add(Rule(true));
        views.Add(Tool(Views, "Plan view", () => Project(true)));
        views.Add(Tool(Views, "3D view", () => Project(false)));
        Link(view, "Plan view", views[0]);
        Link(view, "3D view", views[1]);
        Command(view, "Model Explorer", () => ExplorerTabs.SelectedIndex = 0);
        Command(view, "Properties", () => ExplorerTabs.SelectedIndex = 2);
        var modes = new[]
        {
            ("Select", "M4,2 L4,20 9,15 13,22 16,20 12,13 20,13 Z"),
            ("Point", "M12,1 V7 M12,17 V23 M1,12 H7 M17,12 H23 M9,9 H15 V15 H9 Z"),
            ("Frame", "M5,18 L18,5 M2,16 H7 V21 H2 Z M16,2 H21 V7 H16 Z"),
            ("Column", "M6,3 H18 V6 H14 V18 H18 V21 H6 V18 H10 V6 H6 Z"),
            ("Floor", "M2,14 L9,5 22,9 15,19 Z M6,15 L13,6 M10,17 L17,8"),
            ("Wall", "M3,6 L20,2 V17 L3,22 Z M8,5 V20 M15,4 V18")
        };
        for (int i = 0; i < modes.Length; i++)
        {
            int mode = i;
            void Activate()
            {
                if (mode == 0)
                {
                    viewport.ClearDraft();
                    if (DrawMode.Items.Count > 0) DrawMode.SelectedIndex = 0;
                    if (viewport.Selected is { } id && explorer.Rows.Any(r => r.Item.Id == id)) explorer.Select(id);
                }
                else
                {
                    DrawMode.SelectedIndex = mode;
                }
                viewport.Focus();
            }
            var (label, path) = modes[i];
            var button = Tool(Rail, label, Activate);
            button.Height = 34;
            button.Margin = new(0, 1, 0, 1);
            button.Padding = new(4);
            button.Content = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(path), Stroke = (Brush)FindResource("Ink"), StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Width = 23, Height = 24, Fill = i == 0 ? (Brush)FindResource("FocusLine") : null
            };
            button.IsEnabled = !locked || i == 0;
            button.ToolTip = !button.IsEnabled ? "Prepared model is read-only" :
                i == 0 ? "Select and edit (Esc)" : $"Draw {label.ToLowerInvariant()} on plan";
            ToolTipService.SetShowOnDisabled(button, true);
            drawingButtons.Add(button);
            Link(draw, i == 0 ? "Select Object" : "Draw " + label, button);
            if (i == 0) Rail.Children.Add(Rule(false));
        }
        Rail.Children.Add(Rule(false));
        var precise = new MenuItem { Header = "By coordinates or point ID", IsEnabled = !locked };
        draw.Items.Add(precise);
        foreach (var kind in new[] { "Point", "Frame", "Floor", "Wall" })
        {
            Command(precise, kind + "...", () => BeginDraw(kind));
        }
        var popup = new ContextMenu();
        var byId = Tool(Rail, "Draw by coordinates or ID", () => popup.IsOpen = true, "\uE70F");
        byId.IsEnabled = !locked;
        byId.ContextMenu = popup;
        foreach (var kind in new[] { "Point", "Frame", "Floor", "Wall" })
        {
            var entry = new MenuItem { Header = kind + "..." };
            entry.Click += (_, _) => Guard(() => BeginDraw(kind));
            byId.ContextMenu.Items.Add(entry);
        }
        popup.PlacementTarget = byId;
        popup.Placement = System.Windows.Controls.Primitives.PlacementMode.Right;
        Command(select, "Find object...", () =>
        {
            ExplorerTabs.SelectedIndex = 1;
            Filter.Focus();
        });
        PopulateMenus(file, edit, define, draw, select, assign, analyze, display, design, detailing, options, tools);
        Link(analyze, "Run Analysis", runButton, "F5");
        Link(display, "Analysis results", details);
        Command(help, "Drawing instructions", () => MessageBox.Show(this,
            "Choose a tool on the left and a level above the view.\n\n" +
            "Point and Column use one click. Frame and Wall use two endpoints. Floor uses two opposite corners. " +
            "Columns and walls rise one level. The pencil opens precise coordinate and point-ID tools.\n\n" +
            "Esc returns to selection. Click a member to edit its properties. Assign supports before analysis.",
            "Plan drawing", MessageBoxButton.OK, MessageBoxImage.Information));
    }
}
