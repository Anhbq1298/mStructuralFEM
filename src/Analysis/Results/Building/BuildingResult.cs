using Structural.Core.Domain;
namespace Structural.Analysis.Results;

public record BuildingResult(double WeightN, double[] MassKg, double[] U, double[] Reactions, double[] Base, double ResidualN, Mode[] Modes, FrameAction[] Actions, StoryStability? Stability = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ResultStore Store { get; init; } = new([], []);
}
