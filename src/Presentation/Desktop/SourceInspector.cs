using Structural.Application.Interop;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Windows;
using System.Windows.Controls;

namespace Structural.Hosts.Desktop;

internal sealed class SourceInspector
{
    private readonly Dictionary<ObjectId, SourceObject> items;
    private readonly Dictionary<(string, string), SourceDefinition> definitions;
    private readonly string? version;

    public SourceInspector(PhysicalModel model, CancellationToken token)
    {
        var catalog = EtabsCatalog.Build(model, token);
        items = catalog.Objects.ToDictionary(o => o.Id);
        definitions = catalog.Definitions.ToDictionary(d => (d.Table, d.Name));
        version = catalog.ProgramVersion;
    }

    public SourceObject? Find(ObjectId id) => items.GetValueOrDefault(id);

    public bool Contains(ObjectId id) => items.ContainsKey(id);

    public void Render(StackPanel panel, ObjectId id)
    {
        panel.Children.Clear();
        var item = items[id];
        void Header(string text)
        {
            panel.Children.Add(new TextBlock
            {
                Text = text,
                FontWeight = FontWeights.SemiBold,
                Margin = new(0, 12, 0, 6),
                TextWrapping = TextWrapping.Wrap
            });
        }
        void Row(string key, object? value)
        {
            if (value == null) return;
            var grid = new Grid { Margin = new(0, 3, 0, 3) };
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(118) });
            grid.ColumnDefinitions.Add(new());
            grid.Children.Add(new TextBlock { Text = key, Opacity = .78, TextWrapping = TextWrapping.Wrap });
            var field = new TextBlock { Text = value.ToString(), TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(field, 1);
            grid.Children.Add(field);
            panel.Children.Add(grid);
        }
        void Raw(IEnumerable<SourceRecord> rows)
        {
            foreach (var row in rows)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = $"{row.Line}   {row.Type}   {string.Join(" ", row.Fields)}",
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new(0, 0, 0, 7)
                });
            }
        }
        Header($"{item.Label}   /   {item.Story}");
        Row("ETABS", version ?? "Version unavailable");
        Row("Material", item.Material);
        if (item.Frame is { } f)
        {
            Row("Section", f.Section.Value);
            Row("Role", f.Role);
            Row("Cardinal point", f.CardinalPoint);
            Row("Angle (deg)", f.LocalAxisDegrees);
            Row("Spacing (m)", f.MaxStationSpacingM);
            Row("Min stations", f.MinimumStations);
        }
        if (item.Area is { } a)
        {
            Row("Section", a.Section.Value);
            Row("Role", a.IsWall ? "Wall" : "Floor");
            Row("Diaphragm", a.Diaphragm);
            Row("Behavior", a.DiaphragmType);
            Row("Angle (deg)", a.LocalAxisDegrees);
            Row("Insertion", a.CardinalPoint);
            Row("Pier", a.Pier);
            Row("Mesh", a.MeshType);
            Row("One way", a.OneWayLoadDistribution);
        }
        if (item.Point is { } point)
        {
            Row("XYZ (m)", $"{point.PositionM.X:G9}, {point.PositionM.Y:G9}, {point.PositionM.Z:G9}");
            Row("Restraints", point.Restraints);
            Row("User point", point.UserJoint);
            Row("Diaphragm", point.Diaphragm);
            var values = Etabs22.Values(item);
            Header("Global coordinates");
            void Coordinate(string key, string label)
            {
                if (values.TryGetValue(key, out var value) && value is double number)
                {
                    Row(label, number.ToString("G9"));
                }
            }
            Coordinate("GetCoordCylindrical.R", "Cyl. radius (m)");
            Coordinate("GetCoordCylindrical.Theta", "Theta / A (deg)");
            Coordinate("GetCoordSpherical.R", "Sph. radius (m)");
            Coordinate("GetCoordSpherical.B", "B (deg)");
            if (point.Connections is { } connections)
            {
                Header($"Connected objects ({connections.Length})");
                foreach (var connection in connections)
                {
                    var owner = items[connection.Owner];
                    string location = connection.Family == MemberFamily.Frame
                        ? (connection.LocalIndex == 0 ? "Frame I" : "Frame J")
                        : $"Area corner {connection.LocalIndex + 1}";
                    Row(location, $"{owner.Label} / {owner.Story}");
                }
            }
        }
        if (!item.Loads.IsEmpty)
        {
            Header("Load assignments");
            foreach (var group in item.Loads.GroupBy(l => (l.Pattern, l.Direction)))
            {
                if (group.Count() > 1) Header($"Review repeated {group.Key.Pattern} loads");
                foreach (var load in group)
                {
                    Row($"{load.Pattern}  /  {load.Line}", load.NewtonsPerMetre is double q
                        ? $"{q:G9} N/m" : $"{load.NewtonsPerSquareMetre:G9} N/m2");
                }
            }
        }
        Header("Source records   /   N, mm");
        Raw(item.Records);
        void Definition(string type, string? name)
        {
            if (name == null || !definitions.TryGetValue((type, name), out var definition)) return;
            Header(name);
            foreach (var field in definition.Attributes) Row(field.Key, field.Value);
        }
        Definition("FRAMESECTION", item.Frame?.Section.Value);
        Definition("CONCRETESECTION", item.Frame?.Section.Value);
        Definition("SHELLPROP", item.Area?.Section.Value);
        Definition("MATERIAL", item.Material);
        Definition("DIAPHRAGM", item.Area?.Diaphragm);
    }
}
