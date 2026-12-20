using Structural.Core.Domain;

namespace Structural.Application.Files;

/// <summary>The stored recovery copy of one open document. Dispose removes it and lets go of its place.</summary>
public interface IRecoveryCopy : IDisposable
{
    void Save(PhysicalModel model, string name, string? source, CancellationToken token = default);

    void Clear();
}
