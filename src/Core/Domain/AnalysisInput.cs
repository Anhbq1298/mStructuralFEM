using System.Collections.Immutable;
namespace Structural.Core.Domain;

public record Story(string Name, double Elevation);
public record FrameFactors(double Axial = 1, double Torsion = 1, double Iy = 1, double Iz = 1, double ShearY = 1, double ShearZ = 1, double Angle = 0, bool ReleaseI = false);
public record PhysicalObject(string Label, string Story, string Type, string Section, ImmutableArray<int> Joints, ImmutableArray<int> ElementIndices, int SourceLine)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public FrameRole? RoleOverride { get; init; }
}
public record SourceRecord(int Line, string Type, ImmutableArray<string> Fields);
public record AnalysisInput(string SourceHash, ImmutableArray<Story> Stories, ImmutableArray<double> GravityZ, ImmutableArray<double> Mass,
 ImmutableArray<int> Equations, ImmutableArray<int> StabilizedDofs, double DiagonalRatio, string Profile, ImmutableArray<PhysicalObject> Objects, ImmutableArray<SourceRecord> SourceRecords);
