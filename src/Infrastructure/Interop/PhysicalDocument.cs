using Structural.Analysis.Meshing;
using Structural.Core.Domain;
using System.Text.Json;

namespace Structural.Application.Interop;

public static partial class NativeBuilding
{
    private sealed record PhysicalEnvelope(int Version, string Units, PhysicalModel Model, string Checksum);

    private static readonly JsonSerializerOptions PhysicalOptions = SnapshotEncoding.CreateOptions();

    private static int VersionOf(ReadOnlySpan<byte> bytes)
    {
        var reader = new Utf8JsonReader(bytes);
        if (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
        {
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool version = reader.ValueTextEquals("Version");
                if (!reader.Read())
                {
                    break;
                }
                if (version && reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int value))
                {
                    return value;
                }
                reader.Skip();
            }
        }
        throw new InvalidDataException("MS1000 Missing or invalid version.");
    }

    public static void SavePhysical(string path, PhysicalModel model, CancellationToken token = default) =>
        WritePhysical(path, model, token, replace: true);

    private static void ValidateDocument(PhysicalModel model, CancellationToken token)
    {
        if (model.Imported == null && (model.Points.IsDefaultOrEmpty ||
            model.Validate(token).IsValid && !AnalysisSupport.Check(model).IsValid))
        {
            model.Validate(token).ThrowIfInvalid();
            return;
        }
        Meshing.Build(model, token);
    }

    private static void WritePhysical(string path, PhysicalModel model, CancellationToken token, bool replace)
    {
        token.ThrowIfCancellationRequested();
        if (!path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Expected .mstructural destination.");
        }
        ValidateDocument(model, token);
        var envelope = new PhysicalEnvelope(PhysicalSchema.VersionFor(model), "m-N-kg", model, SnapshotEncoding.PhysicalDigest(model));
        WriteFile(path, JsonSerializer.SerializeToUtf8Bytes(envelope, PhysicalOptions), token, replace);
    }

    public static PhysicalModel ReadPhysical(string path, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var bytes = File.ReadAllBytes(path);
        try
        {
            var model = DecodePhysical(bytes, token);
            ValidateDocument(model, token);
            return model;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"MS1000 Invalid physical document at {ex.Path}.", ex);
        }
    }

    private static PhysicalModel DecodePhysical(byte[] bytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var document = JsonSerializer.Deserialize<PhysicalEnvelope>(bytes, PhysicalOptions);
        if (document is not { Version: 2 or PhysicalSchema.Latest, Units: "m-N-kg", Model: not null })
        {
            throw new InvalidDataException("MS1000 Expected a version 2 or 3 physical document in SI.");
        }
        if (document.Checksum != SnapshotEncoding.PhysicalDigest(document.Model))
        {
            throw new InvalidDataException("MS1000 Physical model checksum mismatch.");
        }
        if (document.Version < PhysicalSchema.VersionFor(document.Model))
        {
            throw new InvalidDataException("MS1000 The document uses version 3 fields but declares version 2.");
        }
        return document.Model;
    }

    public static void Migrate(string source, string destination, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (File.Exists(destination) || Path.GetFullPath(source).Equals(Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("MS1204 Choose a new destination for migration.");
        }
        var bytes = File.ReadAllBytes(source);
        try
        {
            if (VersionOf(bytes) != 1)
            {
                throw new InvalidDataException("MS1204 Migration requires a version 1 document.");
            }
            var building = DecodeVersionOne(bytes, token);
            WritePhysical(destination, PhysicalMigration.FromVersionOne(building, token), token, replace: false);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"MS1000 Invalid source document at {ex.Path}.", ex);
        }
    }
}
