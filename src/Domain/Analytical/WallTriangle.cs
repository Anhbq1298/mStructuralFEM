namespace Structural.Core.Domain;

public record WallTriangle(string Id, int I, int J, int K, Elastic Material, double Thickness, double MembraneScale = 1, double Bending = 0, string Section = "") : IAnalyticalElement
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Thick { get; init; }
}
