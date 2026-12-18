using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record AnalysisInput(string SourceHash, ImmutableArray<Story> Stories, ImmutableArray<double> GravityZ, ImmutableArray<double> Mass,
 ImmutableArray<int> Equations, ImmutableArray<int> StabilizedDofs, double DiagonalRatio, string Profile, ImmutableArray<PhysicalObject> Objects, ImmutableArray<SourceRecord> SourceRecords);
