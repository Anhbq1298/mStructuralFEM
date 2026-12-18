using Structural.Core.Domain;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Structural.Application.Interop;

public static class ProjectFile
{
    private record Envelope(int Version, string Data, string Hash);
    static readonly JsonSerializerOptions Options = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true };
    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)));
    public static Structure Read(string path)
    {
        var e = JsonSerializer.Deserialize<Envelope>(File.ReadAllBytes(path), Options) ?? throw new InvalidDataException();
        if (e.Version != 1 || e.Data == null || Hash(e.Data) != e.Hash) throw new InvalidDataException("Unsupported version or damaged project.");
        var m = JsonSerializer.Deserialize<Structure>(e.Data, Options) ?? throw new InvalidDataException();
        m.Check(); return m;
    }
    public static void Save(string path, Structure m)
    {
        m.Check();
        var data = JsonSerializer.Serialize(m);
        var tmp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(new Envelope(1, data, Hash(data))));
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
        }
        finally { File.Delete(tmp); }
    }
}
