using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class FrameInformationViewModel
{
    public string Title { get; }
    public string Identity { get; }
    public string Provenance { get; }
    public bool IsEditable { get; }
    public string Note => IsEditable ? "Native preview settings. Use Properties to change assignments."
        : "Read-only source. Native values describe the preview. Unavailable fields have no verified source value.";
    public List<KeyValuePair<string, string>> Geometry { get; } = [];
    public List<KeyValuePair<string, string>> Assignments { get; } = [];
    public List<KeyValuePair<string, string>> Loads { get; } = [];

    public FrameInformationViewModel(PhysicalModel model, FrameObject frame, SourceObject? source, string role, double length)
    {
        var imported = source?.Frame;
        IsEditable = model.Imported == null;
        Title = $"{role} Information";
        Identity = $"Story   {model.Definitions.NameOf(frame.Story)}       Label   {frame.Label}       ETABS unique name   {source?.UniqueName ?? "Unavailable"}";
        Provenance = $"Native ID   {frame.Id.Value}     ETABS GUID   {source?.Guid ?? "Unavailable"}";
        foreach (var (key, id) in new[] { ("Point I", frame.I), ("Point J", frame.J) })
        {
            var joint = model.Points.First(p => p.Id == id);
            var p = joint.Position;
            Geometry.Add(new(key, $"{joint.Label} / {model.Definitions.NameOf(joint.Story)}     ({p.X:G8}, {p.Y:G8}, {p.Z:G8}) m"));
        }
        Geometry.Add(new("Length", $"{length:G9} m"));
        void Row(string label, object? value) => Assignments.Add(new(label, value?.ToString() ?? "Unavailable"));
        var settings = frame.Assignments ?? new();
        var factors = frame.Factors ?? new();
        Row("Section property", model.Definitions.NameOf(frame.Section));
        Row("Material", model.Definitions.NameOf(model.Definitions.FrameSections.First(s => s.Id == frame.Section).Material));
        Row("Design orientation", role);
        Row("Native factors", $"A {factors.Axial:G5}   J {factors.Torsion:G5}   Iy {factors.Iy:G5}   Iz {factors.Iz:G5}");
        Row("Native shear factors", $"Y {factors.ShearY:G5}   Z {factors.ShearZ:G5}");
        var releases = imported == null ? factors.ReleaseI ? EndReleases.PinnedI : settings.Releases : imported.Releases;
        static string End(EndFixity end) => string.Join("  ", new[] { "P", "V2", "V3", "T", "M2", "M3" }
            .Zip(end.Components(), (key, k) => $"{key} {k switch { null => "fixed", 0 => "free", _ => k.Value.ToString("G5") }}"));
        Row("Releases I", releases.HasValue ? End(releases.Value.I) : null);
        Row("Releases J", releases.HasValue ? End(releases.Value.J) : null);
        Row("Native end offsets", $"I {settings.Offsets.I:G6} m    J {settings.Offsets.J:G6} m");
        Row("Insertion point", imported == null ? settings.CardinalPoint : imported.CardinalPoint);
        if (imported != null)
        {
            Row("Station spacing (m)", imported.MaxStationSpacingM);
            Row("Minimum stations", imported.MinimumStations);
            Row("Axis angle (deg)", imported.LocalAxisDegrees);
            Row("Auto mesh", imported.AutoMesh);
            Row("Mesh at intersections", imported.MeshAtIntersections);
            Row("Mass modifier", imported.MassModifier);
            Row("Weight modifier", imported.WeightModifier);
            Row("Pier", imported.Pier);
            Row("Spandrel", imported.Spandrel);
        }
        else
        {
            Row("Output stations", settings.Stations is { } stations ? stations.Count : "Automatic");
            Row("Axis angle (rad)", factors.Angle);
        }
        Row("Native groups", frame.Groups.Length == 0 ? "None" : string.Join(", ", frame.Groups.Select(g => model.Definitions.NameOf(DefinitionKind.Group, g))));
        foreach (var load in source?.Loads ?? [])
        {
            Loads.Add(new($"{load.Pattern}   /   line {load.Line}", $"{load.Direction}   {load.NewtonsPerMetre:G8} N/m"));
        }
        if (Loads.Count == 0) Loads.Add(new("Source line loads", "No mapped records. Self-weight and nodal loads are separate."));
    }
}
