using Structural.Analysis.Elements;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;

using System.Windows.Media;
using System.Windows.Data;
namespace Structural.Hosts.Desktop;

public sealed partial class BuildingWindow
{
    readonly TabItem memberTab = new() { Header = "Members" };
    readonly TextBlock note = new() { Margin = new(12) };
    readonly DataGrid groups = MemberTable(), details = MemberTable();
    readonly MemberResultsViewModel members;
    static DataGrid MemberTable() => new() { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal };
    static void Column(DataGrid grid, string header, string field, double weight = 1)
    {
        grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(field), Width = new DataGridLength(weight, DataGridLengthUnitType.Star), MinWidth = 64 });
    }
    void SetupMembers()
    {
        var area = new Grid();
        area.RowDefinitions.Add(new() { Height = new GridLength(1.65, GridUnitType.Star) });
        area.RowDefinitions.Add(new() { Height = GridLength.Auto }); area.RowDefinitions.Add(new());
        memberTab.Content = area;
        Column(groups, "Family", "Family"); Column(groups, "Category", "CategoryName", 1.5); Column(groups, "Objects", "Objects"); Column(groups, "Elements", "Elements"); Column(groups, "Review", "Review");
        groups.RowHeight = 29; groups.ItemsSource = members.Categories; groups.CanUserSortColumns = false; area.Children.Add(groups);
        var filter = new TextBox { Margin = new(0, 8, 0, 8), ToolTip = "Filter by label, story or section" };
        System.Windows.Automation.AutomationProperties.SetName(filter, "Filter by label, story or section");
        var bar = new DockPanel(); bar.Children.Add(new TextBlock { Text = "Label, story or section    ", VerticalAlignment = VerticalAlignment.Center }); bar.Children.Add(filter);
        Grid.SetRow(bar, 1); area.Children.Add(bar);
        Column(details, "Label", "Label"); Column(details, "Story", "Story"); Column(details, "Type", "Role"); Column(details, "Section", "Section", 2); Column(details, "Validation", "Validation", 1.6);
        Grid.SetRow(details, 2); area.Children.Add(details);
        void RefreshList()
        {
            if (groups.SelectedItem is not MemberResultsViewModel.Category group) return;
            members.Select(group, filter.Text);
            details.ItemsSource = members.Visible;
            Draw();
        }
        groups.SelectionChanged += (_, _) => RefreshList(); filter.TextChanged += (_, _) => RefreshList(); details.SelectionChanged += (_, _) => Draw();
        groups.SelectedIndex = 0;
    }
    void DrawMembers(Func<int, Point> at)
    {
        var selected = details.SelectedItem as MemberInfo;
        var visible = members.Visible;
        caption.Text = members.Caption;
        note.Text = MemberResultsViewModel.Description(selected);
        void Render(IEnumerable<MemberInfo> members, bool highlight)
        {
            var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var drawing = geometry.Open())
            {
                foreach (var member in members) foreach (int i in member.ElementIndices)
                {
                    if (member.Family == MemberFamily.Frame)
                    {
                        var frame = study.Model.Frames[i];
                        drawing.BeginFigure(at(frame.I), false, false); drawing.LineTo(at(frame.J), true, false);
                    }
                    else
                    {
                        int[] corners = study.Model.Surface(i)!.Value.Corners;
                        drawing.BeginFigure(at(corners[0]), true, true);
                        foreach (int corner in corners.Skip(1)) drawing.LineTo(at(corner), true, false);
                    }
                }
            }
            geometry.Freeze();
            var brush = (Brush)FindResource(highlight ? "Selected" : "Member");
            var fill = brush.Clone(); fill.Opacity = highlight ? .65 : .15;
            plot.Children.Add(new System.Windows.Shapes.Path { Data = geometry, Stroke = brush, Fill = fill, StrokeThickness = highlight ? 3 : visible.Length > 100 ? .65 : 1.6, Opacity = highlight ? 1 : selected == null ? .8 : .4 });
        }
        Render(visible, false); if (selected != null) Render([selected], true);
    }
}
