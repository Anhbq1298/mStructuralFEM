using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private void RebuildTree(PhysicalModel model)
    {
        ModelTree.Items.Clear();
        TreeViewItem Branch(ItemsControl parent, string title, string glyph, bool open = false)
        {
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 13, Text = glyph, Foreground = (Brush)FindResource("FocusLine"), VerticalAlignment = VerticalAlignment.Center });
            header.Children.Add(new TextBlock { Text = title, FontWeight = parent == ModelTree ? FontWeights.SemiBold : FontWeights.Normal, FontSize = 12, Margin = new(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var branch = new TreeViewItem { Tag = title, Header = header, IsExpanded = open, Padding = new(2, 3, 0, 3) };
            parent.Items.Add(branch);
            return branch;
        }
        var defs = model.Definitions;
        var root = Branch(ModelTree, "Model", "", true);
        var project = Branch(root, "Project", "");
        project.Items.Add(name);
        project.Items.Add("Units   m, N, kg");
        var layout = Branch(root, "Structure layout", "");
        foreach (var story in defs.Stories.OrderByDescending(s => s.Elevation))
        {
            layout.Items.Add($"{defs.NameOf(story.Id)}    {story.Elevation:G6} m");
        }
        var properties = Branch(root, "Properties", "");
        var materials = Branch(properties, "Materials", "");
        foreach (var material in defs.Materials) materials.Items.Add(defs.NameOf(material.Id));
        var sections = Branch(properties, "Frame sections", "");
        foreach (var section in defs.FrameSections) sections.Items.Add(defs.NameOf(section.Id));
        var shells = Branch(properties, "Area sections", "");
        foreach (var shell in defs.ShellSections) shells.Items.Add(defs.NameOf(shell.Id));
        string groupName = model.Imported == null ? "Structural objects" : "Objects and mesh points";
        var objects = Branch(root, $"{groupName} ({explorer.Rows.Length})", "", true);
        foreach (var kind in new[] { "Point", "Beam", "Column", "Brace", "Floor", "Wall" }
            .Concat(explorer.Rows.Select(r => r.Kind)).Distinct())
        {
            var members = explorer.Rows.Where(row => row.Kind == kind).ToArray();
            var branch = Branch(objects, $"{kind}s ({members.Length})", "");
            branch.ItemsSource = members;
            branch.DisplayMemberPath = nameof(ModelRow.Caption);
        }
        var loads = Branch(root, "Load patterns", "");
        foreach (var pattern in defs.LoadPatterns) loads.Items.Add(defs.NameOf(pattern.Id));
        var mass = Branch(root, "Mass source", "");
        mass.Items.Add(defs.MassSource.Name);
    }
}
