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
    MemberInfo[] visible = [];
    record Category(string Family, string CategoryName, int Objects, int Elements, int Review, MemberInfo[] Rows);
    static DataGrid MemberTable() => new() { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, SelectionMode = DataGridSelectionMode.Single, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal };
    static void Column(DataGrid grid, string header, string field, double weight = 1)
    {
        grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(field), Width = new DataGridLength(weight, DataGridLengthUnitType.Star), MinWidth = 64 });
    }
    void SetupMembers()
    {
        var list = MemberCatalog.Classify(study.Model);
        var categories = new List<Category>();
        void Add(string family, string title, IEnumerable<MemberInfo> selection)
        {
            var rows = selection.ToArray();
            categories.Add(new(family, title, rows.Length, rows.Sum(x => x.Elements), rows.Count(x => x.Role == MemberRole.Review), rows));
        }
        Add("All", "All members", list);
        foreach (var family in Enum.GetValues<MemberFamily>())
        {
            var familyRows = list.Where(m => m.Family == family).ToArray();
            Add(family.ToString(), "All " + family.ToString().ToLowerInvariant() + "s", familyRows);
            MemberRole[] roles = family == MemberFamily.Frame ? [MemberRole.Beam, MemberRole.Column, MemberRole.Brace] : [MemberRole.Floor, MemberRole.Wall];
            foreach (var role in roles) Add(family.ToString(), role.ToString(), familyRows.Where(m => m.Role == role));
        }
        if (categories[0].Review > 0) Add("All", "Needs review", list.Where(m => m.Role == MemberRole.Review));
        var area = new Grid();
        area.RowDefinitions.Add(new() { Height = new GridLength(1.65, GridUnitType.Star) });
        area.RowDefinitions.Add(new() { Height = GridLength.Auto }); area.RowDefinitions.Add(new());
        memberTab.Content = area;
        Column(groups, "Family", "Family"); Column(groups, "Category", "CategoryName", 1.5); Column(groups, "Objects", "Objects"); Column(groups, "Elements", "Elements"); Column(groups, "Review", "Review");
        groups.RowHeight = 29; groups.ItemsSource = categories; groups.CanUserSortColumns = false; area.Children.Add(groups);
        var filter = new TextBox { Margin = new(0, 8, 0, 8), ToolTip = "Filter by label, story or section" };
        System.Windows.Automation.AutomationProperties.SetName(filter, "Filter by label, story or section");
        var bar = new DockPanel(); bar.Children.Add(new TextBlock { Text = "Label, story or section    ", VerticalAlignment = VerticalAlignment.Center }); bar.Children.Add(filter);
        Grid.SetRow(bar, 1); area.Children.Add(bar);
        Column(details, "Label", "Label"); Column(details, "Story", "Story"); Column(details, "Type", "Role"); Column(details, "Section", "Section", 2); Column(details, "Validation", "Validation", 1.6);
        Grid.SetRow(details, 2); area.Children.Add(details);
        void RefreshList()
        {
            if (groups.SelectedItem is not Category group) return;
            string query = filter.Text.Trim();
            visible = group.Rows.Where(m => string.Join(" ", m.Label, m.Story, m.Section).Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            details.ItemsSource = visible; Draw();
        }
        groups.SelectionChanged += (_, _) => RefreshList(); filter.TextChanged += (_, _) => RefreshList(); details.SelectionChanged += (_, _) => Draw();
        groups.SelectedIndex = 0;
    }
    void DrawMembers(Func<int, Point> at)
    {
        var selected = details.SelectedItem as MemberInfo;
        caption.Text = $"{visible.Length:N0} objects   /   {visible.Sum(x => x.Elements):N0} elements";
        note.Text = selected == null ? "Select a category, then a member to highlight it." : $"{selected.Label}  ·  {selected.Story}  ·  {selected.Orientation}  ·  {selected.Elements} elements";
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
