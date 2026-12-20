using Structural.Core.Domain;
using System.Text.Json;

namespace Structural.Application.Interop;

/// <summary>Keeps a copy of each edited model in one folder. An open lock file marks the copies that are still in use.</summary>
public sealed class RecoveryStore(string folder)
{
    /// <summary>Starts the copy of one open document.</summary>
    public RecoveryCopy Begin()
    {
        Directory.CreateDirectory(folder);
        return new(folder, Guid.NewGuid().ToString("N"));
    }

    /// <summary>The copies whose program is gone, newest first. An unreadable description is left out.</summary>
    public IReadOnlyList<RecoveryEntry> Abandoned()
    {
        if (!Directory.Exists(folder)) return [];
        var found = new List<RecoveryEntry>();
        foreach (var file in Directory.GetFiles(folder, "*.json"))
        {
            if (RecoveryCopy.InUse(Path.ChangeExtension(file, ".lock"))) continue;
            try
            {
                if (JsonSerializer.Deserialize<RecoveryEntry>(File.ReadAllText(file)) is { } entry && File.Exists(Model(entry.Key))) found.Add(entry);
            }
            catch (Exception error) when (error is JsonException or IOException)
            {
                // The model file stays on disk, but there is nothing to show for it.
            }
        }
        return [.. found.OrderByDescending(e => e.SavedUtc)];
    }

    public PhysicalModel Read(RecoveryEntry entry, CancellationToken token = default) => NativeBuilding.ReadPhysical(Model(entry.Key), token);

    public void Discard(RecoveryEntry entry) => RecoveryCopy.Remove(folder, entry.Key);

    private string Model(string key) => Path.Combine(folder, key + ".mstructural");
}
