using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record PhysicalModel(DocVersion Version, Definitions Definitions, LoadPatternId GravityPattern,
    ImmutableArray<PointObject> Points, ImmutableArray<FrameObject> Frames, ImmutableArray<AreaObject> Areas)
{
    // An absent link collection preserves the existing v2 checksum.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<LinkObject> Links { get; init; }

    // Absent when there are no assignments.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LoadAssignments? Loads { get; init; }

    // Imported subdivisions and external analysis inputs are locked to their source snapshot.
    public ImportedTopology? Imported { get; init; }
}
