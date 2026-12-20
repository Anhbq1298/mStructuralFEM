using Structural.Core.Domain;
using System.Collections.Immutable;
namespace Structural.Analysis.Results;

public record Study(Building Model, BuildingResult Result, bool StoryPDelta)
{
    /// <summary>The stiffness includes the axial forces of the P-Delta preload.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool LoadPDelta { get; init; }

    public ImmutableArray<DirectionPeak>? SpectrumPeaks { get; init; }
}
