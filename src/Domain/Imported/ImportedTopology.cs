using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record ImportedTopology(ImmutableArray<ImportedSegment> Segments, ImmutableArray<ImportedTriangle> Triangles,
    AnalysisInput? Input, string Binding);
