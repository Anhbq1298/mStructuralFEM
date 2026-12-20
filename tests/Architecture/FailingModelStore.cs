using Structural.Application.Files;
using Structural.Core.Domain;

namespace Architecture;

internal sealed class FailingModelStore : IModelStore
{
    public string Filter => "";
    public bool CanSaveInPlace(string path) => true;
    public void Write(string path, PhysicalModel model, CancellationToken token) => throw new IOException("Test write failed.");
    public PhysicalModel Read(string path, CancellationToken token) => throw new NotSupportedException();
    public (PhysicalModel Model, string Report) Import(string path, CancellationToken token) => throw new NotSupportedException();
    public (string Text, string Report) Export(PhysicalModel model, CancellationToken token) => throw new NotSupportedException();
    public void WriteText(string path, string text) => throw new NotSupportedException();
}
