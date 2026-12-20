using Structural.Core.Domain;

namespace Structural.Application.Files;

/// <summary>Rules for opening, saving and exchanging models. It holds no state and asks no questions.</summary>
public sealed class ModelDocuments(IModelStore store)
{
    public string Filter => store.Filter;

    /// <summary>Opens any supported file. Only a native file is saved back in place.</summary>
    public OpenedModel Open(string path, CancellationToken token = default) =>
        new(store.Read(path, token), Path.GetFileName(path), store.CanSaveInPlace(path) ? path : null);

    public (OpenedModel Opened, string Report) Import(string path, CancellationToken token = default)
    {
        var (model, report) = store.Import(path, token);
        return (new(model, Path.GetFileName(path), null), report);
    }

    /// <summary>Saves the model and returns the name it now has.</summary>
    public string Save(string path, PhysicalModel model, CancellationToken token = default)
    {
        store.Write(path, model, token);
        return Path.GetFileName(path);
    }

    /// <summary>Writes the text and, beside it, a report of what was left out. Returns the report.</summary>
    public string Export(string path, PhysicalModel model, CancellationToken token = default)
    {
        var (text, report) = store.Export(model, token);
        token.ThrowIfCancellationRequested();
        store.WriteText(path, text);
        store.WriteText(Path.ChangeExtension(path, ".export.txt"), report);
        return report;
    }
}
