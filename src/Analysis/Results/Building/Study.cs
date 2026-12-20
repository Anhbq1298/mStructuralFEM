using Structural.Core.Domain;
using System.Collections.Immutable;
namespace Structural.Analysis.Results;

public record Study(Building Model, BuildingResult Result, bool StoryPDelta)
{
    public ImmutableArray<DirectionPeak>? SpectrumPeaks { get; init; }
}
