namespace Structural.Core.Domain;

public record Frame(string Id, int I, int J, Elastic Material, double Width, double Depth, FrameFactors? Factors = null, string Section = "") : IAnalyticalElement
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FrameAssignments? Assignments { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public double FloorLoadNPerM { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool UsesGeneralSection { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public FrameBehavior Behavior { get; init; }
}
