using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record Material(MaterialId Id, MaterialKind Kind, double E, double Nu, double WeightDensity,
    double MassDensity, double? Fc = null, double? Fy = null, double? Fu = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }
}
