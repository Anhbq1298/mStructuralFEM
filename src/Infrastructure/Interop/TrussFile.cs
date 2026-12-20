using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Structural.Application.Interop;

/// <summary>Reads the .mstruct files of earlier versions as physical models. New files use .mstructural.</summary>
public static class TrussFile
{
    private sealed record Envelope(int Version, string Data, string Hash);
    private sealed record Joint(int Id, double X, double Y, double Z, bool UX = false, bool UY = false, bool UZ = false, double Fx = 0, double Fy = 0, double Fz = 0);
    private sealed record Bar(int Id, int I, int J, double Area = 0.002, double E = 200e9);
    private sealed record Document(ImmutableArray<Joint> Joints, ImmutableArray<Bar> Bars);

    private static readonly JsonSerializerOptions Options = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true };

    public static PhysicalModel Read(string path)
    {
        var file = JsonSerializer.Deserialize<Envelope>(File.ReadAllBytes(path), Options) ?? throw new InvalidDataException("MS1000 Empty project.");
        if (file.Version != 1 || file.Data == null || Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(file.Data))) != file.Hash)
        {
            throw new InvalidDataException("MS1000 Unsupported version or damaged project.");
        }
        var data = JsonSerializer.Deserialize<Document>(file.Data, Options) ?? throw new InvalidDataException("MS1000 Empty project.");
        if (data.Joints.IsDefault || data.Bars.IsDefault || data.Joints.Any(j => j == null) || data.Bars.Any(b => b == null))
        {
            throw new InvalidDataException("MS1000 Missing joints or bars.");
        }
        return TrussModel.Create(
            [.. data.Joints.Select(j => new TrussModel.Joint($"{j.Id}", new(j.X, j.Y, j.Z),
                (j.UX ? Restraint.U1 : 0) | (j.UY ? Restraint.U2 : 0) | (j.UZ ? Restraint.U3 : 0), new(j.Fx, j.Fy, j.Fz)))],
            [.. data.Bars.Select(b => new TrussModel.Bar($"B{b.Id}", $"{b.I}", $"{b.J}", b.Area, b.E))]);
    }
}
