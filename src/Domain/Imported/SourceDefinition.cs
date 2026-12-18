using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record SourceDefinition(string Table, string Name, ImmutableArray<SourceRecord> Records,
    ImmutableArray<SourceAttribute> Attributes, SourceSection? Section, SourceMaterial? Material,
    ImmutableArray<SourceTerm> Terms);
