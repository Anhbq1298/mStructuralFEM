using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

/// <summary>Uncoupled linear link stiffness in local axes. N/m and N m/rad.</summary>
public sealed record LinkProperty(string Name, double U1 = 0, double U2 = 0, double U3 = 0, double R1 = 0,
    double R2 = 0, double R3 = 0)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Color { get; init; }

    public double[] Components() => [U1, U2, U3, R1, R2, R3];
}
