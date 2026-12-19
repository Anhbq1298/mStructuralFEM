using Microsoft.Win32;
using Structural.Application.Queries;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private readonly Dictionary<string, MenuItem> menuRoots = [];

    private void PopulateMenus(MenuItem file, MenuItem edit, MenuItem define, MenuItem draw, MenuItem select,
        MenuItem assign, MenuItem analyze, MenuItem display, MenuItem design, MenuItem detailing,
        MenuItem options, MenuItem tools)
    {
        foreach (var (key, root) in new[] { ("Edit", edit), ("Define", define), ("Draw", draw), ("Select", select), ("Assign", assign), ("Analyze", analyze) }) menuRoots.Add(key, root);
        MenuItem Entry(MenuItem parent, string text, Action action, string shortcut = "")
        {
            var entry = new MenuItem { Header = text, InputGestureText = shortcut };
            entry.Click += (_, _) => Guard(action);
            parent.Items.Add(entry);
            if (shortcut.Length > 0)
            {
                var gesture = (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(shortcut)!;
                InputBindings.Add(new KeyBinding(new CommunityToolkit.Mvvm.Input.RelayCommand(() =>
                {
                    if (operation == null && entry.IsEnabled) Guard(action);
                }), gesture));
            }
            return entry;
        }
        void Pending(MenuItem parent, params string[] names)
        {
            foreach (string title in names)
            {
                var entry = new MenuItem { Header = title, IsEnabled = false,
                    ToolTip = "This operation is unavailable in the native preview." };
                ToolTipService.SetShowOnDisabled(entry, true);
                parent.Items.Add(entry);
            }
        }
        void Toggle(MenuItem parent, string title, bool initial, Action<bool> update)
        {
            var entry = new MenuItem { Header = title, IsCheckable = true, IsChecked = initial };
            entry.Click += (_, _) =>
            {
                update(entry.IsChecked);
                viewport.InvalidateVisual();
            };
            parent.Items.Add(entry);
        }
        void Reveal(string group, string? property = null)
        {
            ExplorerTabs.SelectedIndex = 0;
            var root = (TreeViewItem)ModelTree.Items[0];
            root.IsExpanded = true;
            var node = root.Items.OfType<TreeViewItem>().First(t => Equals(t.Tag, group));
            node.IsExpanded = true;
            if (property != null)
            {
                node = node.Items.OfType<TreeViewItem>().First(t => Equals(t.Tag, property));
                node.IsExpanded = true;
            }
            node.BringIntoView();
            node.Focus();
        }

        Entry(file, "Capture Picture...", CaptureDrawing);
        Entry(file, "Project Information", () => Reveal("Project"));
        edit.Items.Add(new Separator());
        Entry(edit, "Find object...", () =>
        {
            ExplorerTabs.SelectedIndex = 1;
            Filter.Focus();
        }, "Ctrl+F");
        Entry(define, "Stories", () => Reveal("Structure layout"));
        Pending(define, "Spring Properties");
        define.Items.Add(new Separator());
        draw.Items.Add(new Separator());
        Pending(draw, "Draw Links", "Draw Tendons", "Draw Slab Rebar", "Draw Design Strips");
        Entry(draw, "Snap Options", () => GridSnap.IsDropDownOpen = true).IsEnabled = !locked;
        Entry(draw, "Working Level", () => ActiveLevel.IsDropDownOpen = true);
        Entry(select, "Select Object", () => drawingButtons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), "Ctrl+Q");
        var info = Entry(assign, "Frame Information...", () =>
        {
            if (selection is FrameObject frame) ShowFrameInfo(frame.Id);
        });
        var properties = Entry(assign, "Selected Object Properties", () => ExplorerTabs.SelectedIndex = 2);
        assign.SubmenuOpened += (_, _) =>
        {
            info.IsEnabled = selection is FrameObject;
            properties.IsEnabled = selection != null;
        };
        Entry(analyze, "Check Model...", () => _ = Busy(async token =>
        {
            var model = session.Document;
            await Task.Run(() => model.Validate(token).ThrowIfInvalid(), token);
            Status.Text = "Physical object checks passed. Stability requires a separate analysis.";
        }));
        Entry(analyze, "Mesh Report...", () => _ = Busy(async token =>
        {
            var model = session.Document;
            string text = await Task.Run(() => MeshSummary.Describe(model, token), token);
            Status.Text = "The mesh is ready.";
            ReportWindow("Mesh report", text).ShowDialog();
        }));
        Entry(analyze, "Select Case to Run", () => analysis.IsDropDownOpen = true);
        analyze.Items.Add(new Separator());
        Entry(display, "Undeformed Shape", () => Project(viewport.Camera.Plan), "F4");
        Entry(display, "Object List", () => ExplorerTabs.SelectedIndex = 1, "Ctrl+T");
        Toggle(display, "One Story in Plan", singleLevel, value =>
        {
            singleLevel = value;
            syncLevel?.Invoke();
            if (!viewport.Camera.Plan) Project(true);
        });
        Toggle(display, "Frame Lengths in Plan", false, value =>
        {
            viewport.ShowDimensions = value;
            if (value && !viewport.Camera.Plan) Project(true);
        });
        Toggle(display, "Show Joint Markers", true, value => viewport.ShowJoints = value);
        var colorMenu = new MenuItem { Header = "Color By" };
        display.Items.Add(colorMenu);
        foreach (var (title, mode) in new[] { ("Object Type", ColorMode.ObjectType), ("Section", ColorMode.Section), ("Material", ColorMode.Material),
            ("Story", ColorMode.Story), ("Group", ColorMode.Group) })
        {
            var entry = new MenuItem { Header = title, IsCheckable = true, IsChecked = mode == ColorMode.ObjectType };
            entry.Click += (_, _) =>
            {
                viewport.ColorBy = mode;
                foreach (var item in colorMenu.Items.OfType<MenuItem>()) item.IsChecked = item == entry;
            };
            colorMenu.Items.Add(entry);
        }
        Pending(design, "Steel Frame Design", "Concrete Frame Design", "Composite Beam Design",
            "Shear Wall Design", "Concrete Slab Design");
        Pending(detailing, "Bar Selection and Curtailment", "Concrete Detailing", "Steel Detailing", "Drawing Management");
        var unitMenu = new MenuItem { Header = "Display Units for Forms" };
        options.Items.Add(unitMenu);
        foreach (var set in UnitDisplayService.Sets)
        {
            var entry = new MenuItem { Header = set.Title, IsCheckable = true, IsChecked = set == units.Current };
            entry.Click += (_, _) =>
            {
                units.Current = set;
                foreach (var item in unitMenu.Items.OfType<MenuItem>()) item.IsChecked = Equals(item.Header, set.Title);
            };
            unitMenu.Items.Add(entry);
        }
        Toggle(options, "Dark Theme", ThemePreference.Dark, value =>
        {
            ThemePreference.Change(value);
            Status.Text = "The theme applies to windows opened from now on.";
        });
        Toggle(options, "Show Grid", true, value => viewport.ShowGrid = value);
        Toggle(options, "Show Model Explorer", true, value =>
        {
            ExplorerWidth.MinWidth = value ? 248 : 0;
            ExplorerWidth.Width = new GridLength(value ? 288 : 0);
            ExplorerPane.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            Splitter.Visibility = ExplorerPane.Visibility;
        });
        Entry(tools, "Capture Drawing...", CaptureDrawing);
        Entry(tools, "Fit Model", () => Project(viewport.Camera.Plan));
    }

    private void CaptureDrawing()
    {
        var dialog = new SaveFileDialog { Filter = "PNG image|*.png", DefaultExt = ".png", FileName = "Model" };
        if (dialog.ShowDialog(this) != true) return;
        var dpi = VisualTreeHelper.GetDpi(viewport);
        var image = new RenderTargetBitmap((int)Math.Ceiling(viewport.ActualWidth * dpi.DpiScaleX),
            (int)Math.Ceiling(viewport.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        image.Render(viewport);
        image.Freeze();
        var path = dialog.FileName;
        _ = Busy(async token =>
        {
            await Task.Run(() =>
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = System.IO.File.Create(path);
                encoder.Save(stream);
            }, token);
            Status.Text = "Saved " + path;
        });
    }
}
