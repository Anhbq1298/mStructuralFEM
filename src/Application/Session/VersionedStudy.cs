using Structural.Analysis.Results;
using Structural.Core.Diagnostics;

namespace Structural.Application.Sessions;

public sealed record VersionedStudy(DocVersion Version, Study Study)
{
    public string? CaseName { get; init; }
    public bool HasStaticStations { get; init; }
}
