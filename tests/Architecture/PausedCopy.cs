using Structural.Application.Files;
using Structural.Core.Domain;

namespace Architecture;

/// <summary>A recovery copy whose writes wait for the test. Only its last state is kept.</summary>
internal sealed class PausedCopy : IRecoveryCopy
{
    private readonly SemaphoreSlim started = new(0);
    private readonly SemaphoreSlim allowed = new(0);
    private int writing;

    public PhysicalModel? Stored { get; private set; }
    public int Writes { get; private set; }
    public bool Overlapped { get; private set; }
    public bool Disposed { get; private set; }
    public Exception? Failure { get; set; }

    public Task Started => started.WaitAsync();

    public void Continue() => allowed.Release();

    // It ignores the token, like a write that is past its last check.
    public void Save(PhysicalModel model, string name, string? source, CancellationToken token = default)
    {
        Overlapped |= Interlocked.Increment(ref writing) > 1;
        started.Release();
        allowed.Wait(CancellationToken.None);
        Interlocked.Decrement(ref writing);
        Writes++;
        if (Failure is { } failure) throw failure;
        Stored = model;
    }

    public void Clear()
    {
        Overlapped |= writing > 0;
        Stored = null;
    }

    public void Dispose()
    {
        Clear();
        Disposed = true;
    }
}
