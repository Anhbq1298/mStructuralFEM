using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Files;

/// <summary>Writes the recovery copy of one document, one write at a time. Removing the copy first stops every write that began earlier,
/// so a slow write cannot bring the copy back.</summary>
public sealed class RecoveryWriter(IRecoveryCopy copy) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private CancellationTokenSource writes = new();
    private DocVersion kept;
    private int disposed;

    public bool IsWriting => gate.CurrentCount == 0;

    /// <summary>Stores the model unless this version is stored already. False means that a removal stopped the write.</summary>
    public async Task<bool> Save(PhysicalModel model, string name, string? source)
    {
        var token = Volatile.Read(ref writes).Token;
        try
        {
            await gate.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        try
        {
            if (kept == model.Version) return true;
            // After a failure the files may hold either version.
            kept = default;
            await Task.Run(() => copy.Save(model, name, source, token), token).ConfigureAwait(false);
            kept = model.Version;
            return !token.IsCancellationRequested;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Removes the copy, because the document was saved. Later edits are stored again.</summary>
    public Task Clear()
    {
        Interlocked.Exchange(ref writes, new()).Cancel();
        return Remove();
    }

    /// <summary>Removes the copy for good, because the document closes.</summary>
    public Task End()
    {
        writes.Cancel();
        return Remove();
    }

    private async Task Remove()
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            kept = default;
            copy.Clear();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Waits for a running write. Await End first where the caller must not block.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        writes.Cancel();
        gate.Wait();
        try
        {
            copy.Dispose();
        }
        finally
        {
            gate.Release();
        }
    }
}
