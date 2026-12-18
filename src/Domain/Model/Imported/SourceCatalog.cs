using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record SourceCatalog(string SourceHash, string? ProgramVersion,
    ImmutableArray<SourceObject> Objects, ImmutableArray<SourceDefinition> Definitions,
    ImmutableArray<SourceRecord> OtherRecords, ImmutableArray<string> Diagnostics)
{
    public string Status => "Source properties only. Preview solver inputs are separate.";
}
