using Structural.Application.Files;
using Structural.Application.Interop.E2k;
using Structural.Core.Domain;

namespace Structural.Application.Interop;

/// <summary>Model files on disk.</summary>
public sealed class ModelStore : IModelStore
{
    public string Filter => ModelFiles.Filter;

    public bool CanSaveInPlace(string path) => ModelFiles.IsNative(path);

    public PhysicalModel Read(string path, CancellationToken token) => ModelFiles.Read(path, token);

    public void Write(string path, PhysicalModel model, CancellationToken token) => NativeBuilding.SavePhysical(path, model, token);

    public (PhysicalModel Model, string Report) Import(string path, CancellationToken token)
    {
        var import = E2kImporter.Import(File.ReadLines(path), token);
        return (import.Model, import.Report.ToString());
    }

    public (string Text, string Report) Export(PhysicalModel model, CancellationToken token)
    {
        var export = E2kExporter.Export(model, token: token);
        return (export.Text, export.Report.ToString());
    }

    public void WriteText(string path, string text) => File.WriteAllText(path, text);
}
