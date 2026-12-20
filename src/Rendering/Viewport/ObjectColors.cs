using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Windows.Media;

namespace Structural.Hosts.Viewport;

/// <summary>Colour and legend entry of each frame and shell. A display colour of the section or material wins over the palette.</summary>
public sealed class ObjectColors
{
    private static readonly string[] Palette =
        ["#7C5CC4", "#2F6FD0", "#158F85", "#C9772B", "#B8487A", "#5E8F2F", "#4A9CC2", "#A8832A", "#8A6A5B", "#6B74A8"];

    private readonly Dictionary<ObjectId, (string Name, Color Ink)> items = [];
    public IReadOnlyList<(string Name, Color Ink)> Legend { get; }

    public ObjectColors(PhysicalModel model, ColorMode mode)
    {
        model = model.WithNames();
        var points = model.Points.ToDictionary(p => p.Id);
        var frames = model.Definitions.FrameSections.ToDictionary(s => s.Id);
        var shells = model.Definitions.ShellSections.ToDictionary(s => s.Id);
        var materials = model.Definitions.Materials.ToDictionary(m => m.Id);
        var found = new List<(ObjectId Id, string Name, string? Color)>();
        (string, string?) Material(MaterialId id) => (id.Value, materials.GetValueOrDefault(id)?.Color);
        foreach (var f in model.Frames)
        {
            var section = frames[f.Section];
            var (name, color) = mode switch
            {
                ColorMode.Section => (f.Section.Value, section.Color),
                ColorMode.Material => Material(section.Material),
                ColorMode.Story => (f.Story.Value, null),
                ColorMode.Group => (f.Groups.FirstOrDefault() ?? "No group", null),
                _ => f.Role(points) switch
                {
                    FrameRole.Column => ("Column", "#2F6FD0"),
                    FrameRole.Beam => ("Beam", "#7C5CC4"),
                    _ => ("Brace", "#158F85")
                }
            };
            found.Add((f.Id, name, color));
        }
        foreach (var a in model.Areas)
        {
            var section = a.Role == AreaRole.Opening ? null : shells.GetValueOrDefault(a.Section);
            var (name, color) = section == null ? ("Opening", "#8A8F98") : mode switch
            {
                ColorMode.Section => (section.Id.Value, section.Color),
                ColorMode.Material => Material(section.Material),
                ColorMode.Story => (a.Story.Value, null),
                ColorMode.Group => (a.Groups.FirstOrDefault() ?? "No group", null),
                _ => a.IsWall ? ("Wall", "#E07A5F") : section.Modeling == ShellModelingType.Membrane ? ("Membrane floor", "#A993E0") : ("Floor", "#8A8F98")
            };
            found.Add((a.Id, name, color));
        }
        var names = found.Select(x => x.Name).Distinct().Order(StringComparer.Ordinal).ToArray();
        var ink = names.Select((name, i) => (name, color: Parse(found.First(x => x.Name == name).Color) ?? Parse(Palette[i % Palette.Length])!.Value))
            .ToDictionary(x => x.name, x => x.color);
        foreach (var (id, name, _) in found) items.Add(id, (name, ink[name]));
        Legend = [.. names.Select(n => (n, ink[n]))];
    }

    public Color this[ObjectId id] => items[id].Ink;

    private static Color? Parse(string? hex) => hex == null ? null : (Color)ColorConverter.ConvertFromString(hex);
}
