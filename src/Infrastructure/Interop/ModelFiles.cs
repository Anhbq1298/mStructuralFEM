using Structural.Core.Domain;

namespace Structural.Application.Interop;

/// <summary>Opens any supported model file as one physical model.</summary>
public static class ModelFiles
{
    public const string Filter = "Models|*.mstructural;*.e2k;*.mstruct|mStructural|*.mstructural|ETABS text|*.e2k|Old truss project|*.mstruct";

    /// <summary>Only this format can be saved in place.</summary>
    public static bool IsNative(string path) => path.EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase);

    public static PhysicalModel Read(string path, CancellationToken token = default) =>
        path.EndsWith(".e2k", StringComparison.OrdinalIgnoreCase) ? BuildingText.ParsePhysical(File.ReadLines(path), token)
        : path.EndsWith(".mstruct", StringComparison.OrdinalIgnoreCase) ? TrussFile.Read(path)
        : NativeBuilding.ReadPhysical(path, token);
}
