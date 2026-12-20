using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

/// <summary>Keeps the version 2 layout, which stored floors and walls as separate types.
/// Property order is part of the version 2 checksum.</summary>
internal sealed class AreaObjectConverter : JsonConverter<AreaObject>
{
    [JsonDerivedType(typeof(FloorRow), "Floor")]
    [JsonDerivedType(typeof(WallRow), "Wall")]
    [JsonDerivedType(typeof(OpeningRow), "Opening")]
    private abstract record Row(
        [property: JsonPropertyOrder(1)] ImmutableArray<ObjectId> Corners,
        [property: JsonPropertyOrder(1)] ShellSectionId Section,
        [property: JsonPropertyOrder(3)] ObjectId Id,
        [property: JsonPropertyOrder(3)] string Label,
        [property: JsonPropertyOrder(3)] StoryId Story)
    {
        [JsonPropertyOrder(2)]
        public double MembraneScale { get; init; } = 1;
        [JsonPropertyOrder(2)]
        public double BendingScale { get; init; } = 1;
        [JsonPropertyOrder(4)]
        public ImmutableArray<string> Groups { get; init; } = [];
        [JsonPropertyOrder(4)]
        public int SourceLine { get; init; }
        // Modifiers are written only when the two version 2 scales cannot express them.
        [JsonPropertyOrder(5)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ShellModifiers? Modifiers { get; init; }
        [JsonPropertyOrder(5)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public double? LocalAxisDegrees { get; init; }
        [JsonPropertyOrder(5)]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ObjectMetadata? Metadata { get; init; }
    }

    private sealed record FloorRow(ImmutableArray<ObjectId> Corners, ShellSectionId Section, ObjectId Id, string Label,
        StoryId Story) : Row(Corners, Section, Id, Label, Story)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Diaphragm { get; init; }
    }

    private sealed record WallRow(ImmutableArray<ObjectId> Corners, ShellSectionId Section, ObjectId Id, string Label,
        StoryId Story, string? Pier = null, string? Spandrel = null) : Row(Corners, Section, Id, Label, Story);

    private sealed record OpeningRow(ImmutableArray<ObjectId> Corners, ShellSectionId Section, ObjectId Id, string Label,
        StoryId Story) : Row(Corners, Section, Id, Label, Story);

    public override AreaObject? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var row = JsonSerializer.Deserialize<Row>(ref reader, options);
        if (row == null)
        {
            return null;
        }
        var wall = row as WallRow;
        return new(row.Id, row.Label, row.Story, row.Corners, row.Section,
            row is OpeningRow ? AreaRole.Opening : wall == null ? AreaRole.Floor : AreaRole.Wall)
        {
            Modifiers = row.Modifiers ?? new(row.MembraneScale, row.MembraneScale, row.MembraneScale,
                row.BendingScale, row.BendingScale, row.BendingScale),
            LocalAxisDegrees = row.LocalAxisDegrees,
            Metadata = row.Metadata,
            Groups = row.Groups,
            SourceLine = row.SourceLine,
            Diaphragm = (row as FloorRow)?.Diaphragm,
            Pier = wall?.Pier,
            Spandrel = wall?.Spandrel
        };
    }

    public override void Write(Utf8JsonWriter writer, AreaObject value, JsonSerializerOptions options)
    {
        if (value.Role != AreaRole.Floor && value.Diaphragm != null ||
            value.Role != AreaRole.Wall && (value.Pier != null || value.Spandrel != null))
        {
            throw new JsonException($"Version 2 cannot store the assignments on {value.Label}.");
        }
        var m = value.Modifiers;
        Row row = value.Role switch
        {
            AreaRole.Wall => new WallRow(value.Corners, value.Section, value.Id, value.Label, value.Story, value.Pier, value.Spandrel),
            AreaRole.Opening => new OpeningRow(value.Corners, value.Section, value.Id, value.Label, value.Story),
            _ => new FloorRow(value.Corners, value.Section, value.Id, value.Label, value.Story) { Diaphragm = value.Diaphragm }
        };
        JsonSerializer.Serialize(writer, row with
        {
            MembraneScale = value.MembraneScale,
            BendingScale = value.BendingScale,
            Groups = value.Groups,
            SourceLine = value.SourceLine,
            Modifiers = m.IsIsotropic() && m.Mass == 1 && m.Weight == 1 ? null : m,
            LocalAxisDegrees = value.LocalAxisDegrees,
            Metadata = value.Metadata
        }, options);
    }
}
