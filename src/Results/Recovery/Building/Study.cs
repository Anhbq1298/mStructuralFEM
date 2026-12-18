using Structural.Core.Domain;
namespace Structural.Analysis.Results;

public record Study(Building Model, BuildingResult Result, bool StoryPDelta)
{
    public DirectionPeak[]? SpectrumPeaks { get; init; }
}
