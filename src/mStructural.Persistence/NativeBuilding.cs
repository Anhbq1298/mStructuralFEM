using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Structural;

public static class NativeBuilding
{
    record Document(int Version, string Units, Building Model, string Checksum);
    static readonly JsonSerializerOptions Options = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true };
    static string Digest(Building b) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(b, Options)));
    public static void Save(string path, Building b)
    {
        Validate(b);
        if (!path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Expected .mstructural destination.");
        var tmp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(new Document(1, "m-N-kg", b, Digest(b)), Options));
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
        }
        finally { File.Delete(tmp); }
    }
    public static Building Read(string path)
    {
        var d = JsonSerializer.Deserialize<Document>(File.ReadAllBytes(path), Options) ?? throw new InvalidDataException();
        if (d.Version != 1 || d.Units != "m-N-kg" || d.Model == null || d.Checksum != Digest(d.Model)) throw new InvalidDataException("Damaged or unsupported .mstructural document.");
        Validate(d.Model); return d.Model;
    }
    static void Validate(Building b)
    {
        int n = b.Nodes.Length;
        bool Bad(int i) => i < 0 || i >= n;
        if (n == 0 || b.Nodes.Any(j => j.Restraints is < 0 or > 63 || !double.IsFinite(j.Position.Length())) ||
        b.Nodes.Select(j => (j.Point, j.Story)).Distinct().Count() != n ||
        b.Frames.Any(f => Bad(f.I) || Bad(f.J) || f.I == f.J || f.Width <= 0 || f.Depth <= 0) ||
        b.Panels.Any(p => Bad(p.I) || Bad(p.J) || Bad(p.K) || p.Thickness <= 0 || p.Bending < 0 || p.MembraneScale <= 0) ||
        b.Frames.Select(f => f.Id).Distinct().Count() != b.Frames.Length || b.Panels.Select(p => p.Id).Distinct().Count() != b.Panels.Length)
            throw new InvalidDataException("Invalid identity, geometry or connectivity.");
        if (!b.Members.IsDefaultOrEmpty && b.Input != null) throw new InvalidDataException("Ambiguous physical member mapping.");
        if (!b.Members.IsDefaultOrEmpty || b.Input != null) MemberCatalog.Classify(b);
        if (b.Input is not { } a) return;
        if (a.Objects.IsDefaultOrEmpty || a.Stories.IsDefaultOrEmpty || a.Objects.Any(o => o.Joints.Any(Bad) || o.ElementIndices.IsDefaultOrEmpty ||
        !o.ElementIndices.All(i => i >= 0 && (o.Joints.Length == 2 ? i < b.Frames.Length : i < b.Panels.Length))) ||
        !a.Stories.Zip(a.Stories.Skip(1), (x, y) => x.Elevation < y.Elevation).All(x => x)) throw new InvalidDataException("Broken physical object links or elevations.");
        var active = a.Equations.Where(i => i >= 0).Order().ToArray();
        if (a.Equations.Length != 6 * n || a.Mass.Length != n || a.GravityZ.Length != n || a.Mass.Any(x => x < 0) ||
        a.DiagonalRatio is < 0 or > 1e-10 || a.Equations.Any(x => x < -1) || !active.SequenceEqual(Enumerable.Range(0, active.Length)) ||
        a.StabilizedDofs.Any(i => i < 0 || i >= 6 * n || a.Equations[i] < 0) || a.StabilizedDofs.Distinct().Count() != a.StabilizedDofs.Length)
            throw new InvalidDataException("Invalid analysis inputs.");
        for (int i = 0; i < 6 * n; i++)
        {
            bool locked = (b.Nodes[i / 6].Restraints & (1 << (i % 6))) != 0;
            if (locked && a.Equations[i] >= 0 || !locked && a.Equations[i] < 0 && i % 6 == 2 && a.GravityZ[i / 6] != 0) throw new InvalidDataException($"Invalid constraint at DOF {i}.");
        }
    }
}
