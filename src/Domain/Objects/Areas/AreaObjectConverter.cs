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
    }

    private sealed record FloorRow(ImmutableArray<ObjectId> Corners, ShellSectionId Section, ObjectId Id, string Label,
        StoryId Story) : Row(Corners, Section, Id, Label, Story)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Diaphragm { get; init; }
    }

    private sealed record WallRow(ImmutableArray<ObjectId> Corners, ShellSectionId Section, ObjectId Id, string Label,
        StoryId Story, string? Pier = null, string? Spandrel = null) : Row(Corners, Section, Id, Label, Story);

    public override AreaObject? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var row = JsonSerializer.Deserialize<Row>(ref reader, options);
        if (row == null)
        {
            return null;
        }
        var wall = row as WallRow;
        return new(row.Id, row.Label, row.Story, row.Corners, row.Section, wall == null ? AreaRole.Floor : AreaRole.Wall)
        {
            MembraneScale = row.MembraneScale,
            BendingScale = row.BendingScale,
            Groups = row.Groups,
            SourceLine = row.SourceLine,
            Diaphragm = (row as FloorRow)?.Diaphragm,
            Pier = wall?.Pier,
            Spandrel = wall?.Spandrel
        };
    }

    public override void Write(Utf8JsonWriter writer, AreaObject value, JsonSerializerOptions options)
    {
        if (value.IsWall ? value.Diaphragm != null : value.Pier != null || value.Spandrel != null)
        {
            throw new JsonException($"Version 2 cannot store the assignments on {value.Label}.");
        }
        Row row = value.IsWall
            ? new WallRow(value.Corners, value.Section, value.Id, value.Label, value.Story, value.Pier, value.Spandrel)
            : new FloorRow(value.Corners, value.Section, value.Id, value.Label, value.Story) { Diaphragm = value.Diaphragm };
        JsonSerializer.Serialize(writer, row with
        {
            MembraneScale = value.MembraneScale,
            BendingScale = value.BendingScale,
            Groups = value.Groups,
            SourceLine = value.SourceLine
        }, options);
    }
}
