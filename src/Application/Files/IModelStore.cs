using Structural.Core.Domain;

namespace Structural.Application.Files;

/// <summary>Reads and writes model files. Infrastructure supplies it.</summary>
public interface IModelStore
{
    /// <summary>The file types that can be opened, in the form a file picker takes.</summary>
    string Filter { get; }

    /// <summary>True for a format that keeps the whole model.</summary>
    bool CanSaveInPlace(string path);

    PhysicalModel Read(string path, CancellationToken token);

    void Write(string path, PhysicalModel model, CancellationToken token);

    /// <summary>Reads ETABS text and reports what was left out.</summary>
    (PhysicalModel Model, string Report) Import(string path, CancellationToken token);

    /// <summary>Makes ETABS text and reports what was left out.</summary>
    (string Text, string Report) Export(PhysicalModel model, CancellationToken token);

    void WriteText(string path, string text);
}
