using Structural.Core.Domain;
namespace Structural.Analysis.Results;

public record Result(double[] Displacement, double[] Reaction, double[] Axial, double MaxResidual);
public record FrameAction(string Member, double[] Local);
public record Mode(double Period, double[] Participation, double Residual, double[] Shape);
public record StoryStability(double GravityFactor, double[] Shape, double Residual);
public record BuildingResult(double WeightN, double[] MassKg, double[] U, double[] Reactions, double[] Base, double ResidualN, Mode[] Modes, FrameAction[] Actions, StoryStability? Stability = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ResultStore Store { get; init; } = new([], []);
}
public record DirectionPeak(string Direction, double ParticipatingPercent, double ShearN, double AppliedScale, double[] AbsoluteDisplacements, double[] SignedAtPositiveShear);
public record Study(Building Model, BuildingResult Result, bool StoryPDelta)
{
    public DirectionPeak[]? SpectrumPeaks { get; init; }
}
