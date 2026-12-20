using Structural.Analysis.Meshing;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Structural.Application.Interop;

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
        RequireVersionOneFrames(b);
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
            if (VersionOf(bytes) is 2 or PhysicalSchema.Latest)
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

    internal static void RequireVersionOneFrames(Building b)
    {
        if (!b.Frames.IsDefault && b.Frames.Any(f => f != null && (f.Assignments != null || f.Behavior != FrameBehavior.Frame)) ||
            !b.Panels.IsDefault && b.Panels.Any(p => p?.Thick == true) || !b.Diaphragms.IsDefaultOrEmpty || !b.WeightSpans.IsDefaultOrEmpty || !b.Others.IsDefaultOrEmpty || !b.JointMasses.IsDefaultOrEmpty || !b.Quads.IsDefaultOrEmpty)
        {
            throw new InvalidDataException("MS1502 Advanced assignments require a physical v2 document.");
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
        RequireVersionOneFrames(document.Model);
        Validate(document.Model, token).ThrowIfInvalid();
        return document.Model;
    }

    public static ValidationResult Validate(Building b, CancellationToken token = default) =>
        SnapshotValidation.Validate(b, token);
}
