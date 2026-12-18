using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Structural;

public static partial class NativeBuilding
{
    record Document(int Version, string Units, Building Model, string Checksum);
    static readonly JsonSerializerOptions Options = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true };
    static string Digest(Building b) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(b, Options)));
    public static void Save(string path, Building b) => Save(path, b, default);

    public static void Save(string path, Building b, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var members = b.Input?.Objects ?? b.Members;
        if (!b.Frames.IsDefault && b.Frames.Any(frame => frame is { UsesGeneralSection: true }) ||
            !members.IsDefault && members.Any(member => member?.RoleOverride != null))
        {
            throw new InvalidDataException("MS1203 General sections and explicit role overrides require a physical version 2 document.");
        }
        Validate(b, token).ThrowIfInvalid();
        if (!path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Expected .mstructural destination.");
        WriteFile(path, JsonSerializer.SerializeToUtf8Bytes(new Document(1, "m-N-kg", b, Digest(b)), Options), token);
    }

    private static void WriteFile(string path, byte[] bytes, CancellationToken token, bool replace = true)
    {
        token.ThrowIfCancellationRequested();
        var tmp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, bytes);
            token.ThrowIfCancellationRequested();
            if (replace && File.Exists(path))
            {
                File.Replace(tmp, path, path + ".bak");
            }
            else
            {
                File.Move(tmp, path);
            }
        }
        finally { File.Delete(tmp); }
    }
    public static Building Read(string path) => Read(path, default);

    public static Building Read(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (VersionOf(bytes) == 2)
            {
                return Meshing.Build(DecodePhysical(bytes, token), token);
            }
            return DecodeVersionOne(bytes, token);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"MS1000 Invalid document at {ex.Path}: {ex.Message}", ex);
        }
    }

    private static Building DecodeVersionOne(byte[] bytes, CancellationToken token)
    {
        var document = JsonSerializer.Deserialize<Document>(bytes, Options);
        if (document is not { Version: 1, Units: "m-N-kg", Model: not null })
        {
            throw new InvalidDataException("MS1000 Missing model or unsupported version or units.");
        }
        token.ThrowIfCancellationRequested();
        if (document.Checksum != Digest(document.Model))
        {
            throw new InvalidDataException("MS1000 Model checksum mismatch.");
        }
        Validate(document.Model, token).ThrowIfInvalid();
        return document.Model;
    }

    public static ValidationResult Validate(Building b, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var errors = new DiagnosticBag();
        ObjectRef model = new("Document", "Model");
        if (b.Nodes.IsDefaultOrEmpty || b.Frames.IsDefault || b.Panels.IsDefault)
        {
            errors.Error("MS1001", model, "Supply nodes and initialized element collections.");
            return errors.Result();
        }
        int n = b.Nodes.Length;
        bool Bad(int i) => i < 0 || i >= n || b.Nodes[i] is null;
        var points = new HashSet<(string, string)>();
        foreach (var node in b.Nodes)
        {
            token.ThrowIfCancellationRequested();
            var location = new ObjectRef("Point", node?.Point ?? "?", node?.Story ?? "");
            if (node == null || string.IsNullOrWhiteSpace(node.Point) || !points.Add((node.Point, node.Story)))
            {
                errors.Error("MS1001", location, "Point is missing or duplicated on this story.");
            }
            if (node != null && node.Restraints is < 0 or > 63)
            {
                errors.Error("MS1001", location, "Restraint mask must be between 0 and 63.");
            }
            if (node != null && !double.IsFinite(node.Position.Length()))
            {
                errors.Error("MS1001", location, "Coordinates must be finite.");
            }
        }
        var labels = new HashSet<string>();
        static bool Positive(double x) => double.IsFinite(x) && x > 0;
        static bool MaterialValid(Elastic? m) => m != null && Positive(m.E) && m.Nu is > -1 and < 0.5 &&
            double.IsFinite(m.WeightDensity) && m.WeightDensity >= 0;
        foreach (var frame in b.Frames)
        {
            token.ThrowIfCancellationRequested();
            var location = new ObjectRef("Frame", frame?.Id ?? "?", frame != null && !Bad(frame.J) ? b.Nodes[frame.J].Story : "");
            if (frame == null || string.IsNullOrWhiteSpace(frame.Id) || !labels.Add(frame.Id))
            {
                errors.Error("MS1002", location, "Missing or duplicate frame identity.");
            }
            if (frame == null)
            {
                continue;
            }
            if (Bad(frame.I) || Bad(frame.J) ||
                (b.Nodes[frame.J].Position - b.Nodes[frame.I].Position).Length() <= 1e-10)
            {
                errors.Error("MS1002", location, "Invalid endpoints or degenerate span.");
            }
            if (!Positive(frame.Width) || !Positive(frame.Depth))
            {
                errors.Error("MS1002", location, "Width and depth must be finite and positive.");
            }
            if (!MaterialValid(frame.Material))
            {
                errors.Error("MS1002", location, "Invalid elastic material.");
            }
            if (frame.Factors is { } f && (!double.IsFinite(f.Angle) || !Positive(f.Axial) || !Positive(f.Torsion)
                || !Positive(f.Iy) || !Positive(f.Iz) || !Positive(f.ShearY) || !Positive(f.ShearZ)))
            {
                errors.Error("MS1002", location, "Invalid frame angle or stiffness modifier.");
            }
        }
        labels.Clear();
        foreach (var panel in b.Panels)
        {
            token.ThrowIfCancellationRequested();
            var location = new ObjectRef("Shell", panel?.Id ?? "?", panel != null && !Bad(panel.K) ? b.Nodes[panel.K].Story : "");
            if (panel == null || string.IsNullOrWhiteSpace(panel.Id) || !labels.Add(panel.Id))
            {
                errors.Error("MS1003", location, "Missing or duplicate shell identity.");
            }
            if (panel == null)
            {
                continue;
            }
            if (Bad(panel.I) || Bad(panel.J) || Bad(panel.K) ||
                (b.Nodes[panel.J].Position - b.Nodes[panel.I].Position).Cross(b.Nodes[panel.K].Position - b.Nodes[panel.I].Position).Length() <= 1e-10)
            {
                errors.Error("MS1003", location, "Invalid triangle connectivity or degenerate face.");
            }
            if (!Positive(panel.Thickness) || !Positive(panel.MembraneScale) ||
                panel.Bending < 0 || !double.IsFinite(panel.Bending))
            {
                errors.Error("MS1003", location, "Invalid thickness, membrane or bending modifier.");
            }
            if (!MaterialValid(panel.Material))
            {
                errors.Error("MS1003", location, "Invalid elastic material.");
            }
        }
        if (!b.Members.IsDefaultOrEmpty && b.Input != null)
        {
            errors.Error("MS1004", model, "Ambiguous physical member mapping.");
        }
        if (b.Input is { } a)
        {
            ValidatePrepared(b, a, errors, token);
        }
        foreach (var diagnostic in MemberCatalog.Inspect(b, token).Validation.Diagnostics)
        {
            errors.Add(diagnostic);
        }
        return errors.Result();
    }

    private static void ValidatePrepared(Building b, AnalysisInput a, DiagnosticBag errors, CancellationToken token)
    {
        ObjectRef model = new("Document", "AnalysisInput");
        if (a.Objects.IsDefaultOrEmpty || a.Stories.IsDefaultOrEmpty ||
            a.SourceRecords.IsDefault || a.SourceRecords.Any(r => r == null || r.Fields.IsDefault))
        {
            errors.Error("MS1006", model, "Missing or incomplete source records, objects or stories.");
        }
        if (!a.Stories.IsDefaultOrEmpty)
        {
            double last = double.NegativeInfinity;
            foreach (var story in a.Stories)
            {
                if (story == null || !double.IsFinite(story.Elevation) || story.Elevation <= last)
                {
                    errors.Error("MS1006", new("Story", story?.Name ?? "?"), "Story elevations must be finite and strictly increasing.");
                    continue;
                }
                last = story.Elevation;
            }
        }
        const int dofs = 6;
        const int vertical = 2;
        int count = b.Nodes.Length;
        bool equationsAvailable = !a.Equations.IsDefault && a.Equations.Length == dofs * count;
        bool massesAvailable = !a.Mass.IsDefault && a.Mass.Length == count;
        bool gravityAvailable = !a.GravityZ.IsDefault && a.GravityZ.Length == count;
        if (!equationsAvailable || !massesAvailable || !gravityAvailable)
        {
            errors.Error("MS1007", model, "Require six equations, one mass and one gravity load per point.");
        }
        if (!double.IsFinite(a.DiagonalRatio) || a.DiagonalRatio is < 0 or > 1e-10 || a.StabilizedDofs.IsDefault)
        {
            errors.Error("MS1007", model, "Invalid declared diagonal correction.");
        }
        if (equationsAvailable && !a.StabilizedDofs.IsDefault)
        {
            var seen = new HashSet<int>();
            foreach (var index in a.StabilizedDofs)
            {
                if (index < 0 || index >= a.Equations.Length || a.Equations[index] < 0 || !seen.Add(index))
                {
                    errors.Error("MS1007", model, $"Invalid or repeated correction at DOF {index}.");
                }
            }
        }
        var numbered = new HashSet<int>();
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            var node = b.Nodes[i];
            var location = new ObjectRef("Point", node?.Point ?? "?", node?.Story ?? "");
            if (massesAvailable && (a.Mass[i] < 0 || !double.IsFinite(a.Mass[i])))
            {
                errors.Error("MS1007", location, "Mass must be finite and nonnegative.");
            }
            if (gravityAvailable && !double.IsFinite(a.GravityZ[i]))
            {
                errors.Error("MS1007", location, "Gravity load must be finite.");
            }
            if (!equationsAvailable)
            {
                continue;
            }
            for (int component = 0; component < dofs; component++)
            {
                int index = dofs * i + component;
                int equation = a.Equations[index];
                if (equation < -1 || equation >= 0 && !numbered.Add(equation))
                {
                    errors.Error("MS1007", location, $"Invalid or repeated equation {equation} at DOF {index}.");
                }
                if (node == null)
                {
                    continue;
                }
                bool locked = (node.Restraints & (1 << component)) != 0;
                bool loaded = gravityAvailable && component == vertical && a.GravityZ[i] != 0;
                if (locked && equation >= 0 || !locked && loaded && equation < 0)
                {
                    errors.Error("MS1008", location, $"Inconsistent equation at DOF {index}.");
                }
            }
        }
        if (numbered.Any(number => number >= numbered.Count))
        {
            errors.Error("MS1007", model, "Active equation numbers must be contiguous from zero.");
        }
    }
}
