using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public static class SnapshotEncoding
{
    public static JsonSerializerOptions CreateOptions() => new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private static readonly JsonSerializerOptions PhysicalOptions = CreateOptions();

    public static string PhysicalDigest(PhysicalModel model) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(model, PhysicalOptions)));

    public static string Binding(PhysicalModel model) =>
        PhysicalDigest(model with { Imported = model.Imported! with { Binding = "" } });
}
