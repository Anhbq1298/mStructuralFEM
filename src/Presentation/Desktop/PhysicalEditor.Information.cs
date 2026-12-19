using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private void ShowFrameInfo(ObjectId id)
    {
        if (operation != null) return;
        if (DrawMode.SelectedIndex > 0) DrawMode.SelectedIndex = 0;
        explorer.Select(id);
        if (selection is not FrameObject frame) return;
        var row = explorer.Rows.First(r => r.Item.Id == id);
        var data = new FrameInformationViewModel(session.Document, frame, inspector?.Find(id), row.Kind, explorer.Lengths[id]);
        var body = new DockPanel { Margin = new(16) };
        var window = new Window
        {
            Title = data.Title, Owner = this, Content = body,
            Width = 755, Height = 605, MinWidth = 555, MinHeight = 365,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Background,
            Foreground = Foreground, FontFamily = FontFamily, FontSize = 13
        };
        var identity = new StackPanel { Margin = new(0, 0, 0, 13) };
        identity.Children.Add(new TextBlock { Text = "Object ID", FontWeight = FontWeights.SemiBold });
        identity.Children.Add(new TextBlock { Text = data.Identity, Margin = new(0, 7, 0, 4), TextWrapping = TextWrapping.Wrap });
        identity.Children.Add(new TextBlock { Text = data.Provenance, Opacity = .75, TextWrapping = TextWrapping.Wrap });
        DockPanel.SetDock(identity, Dock.Top);
        body.Children.Add(identity);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        body.Children.Add(buttons);
        if (!locked)
        {
            var edit = new Button { Content = "Edit in Properties", Margin = new(0, 0, 8, 0) };
            edit.Click += (_, _) => window.DialogResult = true;
            buttons.Children.Add(edit);
        }
        buttons.Children.Add(new Button { Content = "Close", IsCancel = true, MinWidth = 90 });
        var note = new TextBlock
        {
            Text = locked ? "Read-only source. Native values describe the preview. Unavailable fields have no verified source value."
                : "Native preview settings. Use Properties to change assignments.",
            TextWrapping = TextWrapping.Wrap, Margin = new(2, 10, 0, 0)
        };
        DockPanel.SetDock(note, Dock.Bottom);
        body.Children.Add(note);
        var tabs = new TabControl { ItemContainerStyle = (Style)FindResource("SideTab") };
        body.Children.Add(tabs);
        void Page(string name, List<KeyValuePair<string, string>> rows)
        {
            var grid = new DataGrid
            {
                IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
                CanUserSortColumns = false, HeadersVisibility = DataGridHeadersVisibility.Column,
                ItemsSource = rows, RowHeight = 26, FontSize = 12, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal
            };
            grid.Columns.Add(new DataGridTextColumn { Header = "Property", Binding = new Binding("Key"), Width = 190 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Value", Binding = new Binding("Value"), MinWidth = 430,
                Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            tabs.Items.Add(new TabItem { Header = name, Content = grid });
        }
        Page("Geometry", data.Geometry);
        Page("Assignments", data.Assignments);
        Page("Loads", data.Loads);
        foreach (var label in new[] { "Design", "Design overwrites" })
        {
            var tab = new TabItem { Header = label, IsEnabled = false, ToolTip = "Design settings are not implemented." };
            ToolTipService.SetShowOnDisabled(tab, true);
            tabs.Items.Add(tab);
        }
        tabs.SelectedIndex = 1;
        if (UiTestHarness.FileName is { } file && file.Contains("BeamInfo"))
        {
            window.ContentRendered += (_, _) =>
            {
                UiTestHarness.CaptureWindow(window, file);
                window.Close();
            };
        }
        if (window.ShowDialog() == true) ExplorerTabs.SelectedIndex = 2;
    }
}
