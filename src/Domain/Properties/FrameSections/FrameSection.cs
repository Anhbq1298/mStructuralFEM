using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

[JsonDerivedType(typeof(RectangleSection), "Rectangle")]
[JsonDerivedType(typeof(GeneralSection), "General")]
public abstract record FrameSection(FrameSectionId Id, MaterialId Material)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FrameModifiers? Modifiers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public FrameBehavior Behavior { get; init; }
}
