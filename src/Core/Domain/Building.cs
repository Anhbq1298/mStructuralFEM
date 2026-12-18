using System.Collections.Immutable;
namespace Structural.Core.Domain;

public readonly record struct V3(double X, double Y, double Z)
{
    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator *(V3 a, double t) => new(a.X * t, a.Y * t, a.Z * t);
    public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public V3 Cross(V3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public double Length() => Math.Sqrt(Dot(this));
    public V3 Unit() => Length() > 1e-10 ? this * (1 / Length()) : throw new InvalidDataException("Degenerate geometry.");
    public double this[int i] => i switch { 0 => X, 1 => Y, 2 => Z, _ => throw new IndexOutOfRangeException() };
}
public record FloorNode(string Point, string Story, V3 Position, int Restraints = 0);
public record Elastic(double E, double Nu, double WeightDensity);
public record Frame(string Id, int I, int J, Elastic Material, double Width, double Depth, FrameFactors? Factors = null, string Section = "")
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FrameAssignments? Assignments { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public double FloorLoadNPerM { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool UsesGeneralSection { get; init; }
}
public record WallTriangle(string Id, int I, int J, int K, Elastic Material, double Thickness, double MembraneScale = 1, double Bending = 0, string Section = "")
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Thick { get; init; }
}
public record Building(ImmutableArray<FloorNode> Nodes, ImmutableArray<Frame> Frames, ImmutableArray<WallTriangle> Panels, AnalysisInput? Input = null,
 [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<PhysicalObject> Members = default)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<RigidDiaphragm> Diaphragms { get; init; } = [];
}

public sealed record RigidDiaphragm(string Name, ImmutableArray<int> Nodes);
