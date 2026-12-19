using System.Collections.Immutable;

namespace Structural.Analysis.Results;

/// <summary>Response of one analysis. Nodal vectors hold six global components per node. Nothing in it can be changed after the run.</summary>
public record BuildingResult(double WeightN, ImmutableArray<double> MassKg, ImmutableArray<double> U, ImmutableArray<double> Reactions,
    ImmutableArray<double> Base, double ResidualN, ImmutableArray<Mode> Modes, ImmutableArray<FrameAction> Actions, StoryStability? Stability = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ResultStore Store { get; init; } = new([], []);
}
