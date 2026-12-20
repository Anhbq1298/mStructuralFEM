using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Core.Diagnostics;

namespace Structural.Application.Sessions;

public sealed record VersionedStudy(DocVersion Version, Study Study)
{
    /// <summary>Every case of the analysis, with the combinations that can be read from them.</summary>
    public required AnalysisRun Run { get; init; }
    public string? CaseName { get; init; }
    public bool HasStaticStations { get; init; }
}
