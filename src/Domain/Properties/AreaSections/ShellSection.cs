using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonDerivedType(typeof(SlabSection), "Slab")]
[JsonDerivedType(typeof(DeckSection), "Deck")]
[JsonDerivedType(typeof(WallSection), "Wall")]
public abstract record ShellSection(ShellSectionId Id, MaterialId Material, double Thickness, ShellModelingType Modeling)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShellModifiers? Modifiers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GravityDistribution? Distribution { get; init; }
}
