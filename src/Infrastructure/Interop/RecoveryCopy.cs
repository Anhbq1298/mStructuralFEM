using Structural.Application.Files;
using Structural.Core.Domain;
using System.Text.Json;

namespace Structural.Application.Interop;

/// <summary>The recovery copy of one open document. Dispose removes it, which happens only on a normal close.</summary>
public sealed class RecoveryCopy : IRecoveryCopy
{
    private readonly string folder;
    private readonly string key;
    private readonly FileStream held;

    internal RecoveryCopy(string folder, string key)
    {
        this.folder = folder;
        this.key = key;
        // The system closes this handle when the program ends in any way.
        held = new(Path.Combine(folder, key + ".lock"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    /// <summary>Writes the model first. A copy without its description is ignored.</summary>
    public void Save(PhysicalModel model, string name, string? source, CancellationToken token = default)
    {
        var file = Path.Combine(folder, key + ".mstructural");
        NativeBuilding.SavePhysical(file, model, token);
        File.Delete(file + ".bak");
        File.WriteAllText(Path.Combine(folder, key + ".json"), JsonSerializer.Serialize(new RecoveryEntry(key, name, source, DateTime.UtcNow)));
    }

    /// <summary>Removes the stored copy, because the document was saved.</summary>
    public void Clear() => Remove(folder, key);

    public void Dispose()
    {
        try
        {
            Clear();
        }
        finally
        {
            held.Dispose();
        }
    }

    /// <summary>Writes the copy and lets go of it, as a program that ends without closing its documents does.</summary>
    public void Leave(PhysicalModel model, string name, string? source = null)
    {
        Save(model, name, source);
        held.Dispose();
    }

    internal static void Remove(string folder, string key)
    {
        foreach (var ending in new[] { ".json", ".mstructural", ".mstructural.bak" }) File.Delete(Path.Combine(folder, key + ending));
    }

    internal static bool InUse(string file)
    {
        if (!File.Exists(file)) return false;
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
