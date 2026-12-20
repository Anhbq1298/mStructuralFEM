using System.IO;
using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>What a form may use: the current model, the selection, display units and one way to submit edits.</summary>
internal sealed class FormContext : IDisposable
{
    private readonly Session session;
    private readonly Action changed;
    private readonly DocumentViewModel? document;
    private bool disposed;
    private readonly Func<ImmutableArray<IModelCommand>, Task<string?>> submit;

    public FormContext(Session session, SelectionService selection, UnitDisplayService units,
        Func<ImmutableArray<IModelCommand>, Task<string?>>? submit = null, DocumentViewModel? document = null)
    {
        this.session = session;
        Selection = selection;
        Units = units;
        this.submit = submit ?? Direct;
        var ui = SynchronizationContext.Current;
        int thread = Environment.CurrentManagedThreadId;
        // An analysis ends on a worker thread, and commands and controls may change only on the UI thread.
        this.document = document;
        changed = () =>
        {
            if (ui == null || thread == Environment.CurrentManagedThreadId) LockChanged?.Invoke();
            else ui.Post(_ => Announce(), null);
        };
        session.LockChanged += changed;
    }

    public void Announce()
    {
        if (!disposed) LockChanged?.Invoke();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        session.LockChanged -= changed;
        LockChanged = null;
    }

    /// <summary>The lock changed. Raised on the thread that made this context.</summary>
    public event Action? LockChanged;

    public SelectionService Selection { get; }
    public UnitDisplayService Units { get; }
    public Session Session => session;
    public PhysicalModel Model => session.Document;

    /// <summary>Why the model cannot be edited now, or null.</summary>
    public string? LockReason => Model.Imported != null ? "The imported mesh is read-only."
        : session.Locked ? "The model is locked by its results. Unlock it to edit. The results then become stale."
        : document?.NeedsRefresh == true ? DocumentViewModel.RefreshWarning
        : document?.CanEdit == false ? "Wait until the current operation ends." : null;

    /// <summary>Runs the commands as one undo step. Returns the error, or null.</summary>
    public Task<string?> Submit(ImmutableArray<IModelCommand> commands) => submit(commands);

    public async Task<EditOutcome> Apply(ImmutableArray<IModelCommand> commands)
    {
        if (disposed) return new(EditOutcome.State.Rejected, "The document is closed.");
        if (document != null) return await document.Apply((_, _) => commands);
        return await submit(commands) is { } error ? new(EditOutcome.State.Rejected, error)
            : new(EditOutcome.State.Committed);
    }

    private Task<string?> Direct(ImmutableArray<IModelCommand> commands)
    {
        try
        {
            session.Execute(commands);
            return Task.FromResult<string?>(null);
        }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException)
        {
            return Task.FromResult<string?>(error.Message);
        }
    }
}
