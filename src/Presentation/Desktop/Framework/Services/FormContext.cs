using System.IO;
using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>What a form may use: the current model, the selection, display units and one way to submit edits.</summary>
internal sealed class FormContext
{
    private readonly Session session;
    private readonly Func<ImmutableArray<IModelCommand>, Task<string?>> submit;

    public FormContext(Session session, SelectionService selection, UnitDisplayService units,
        Func<ImmutableArray<IModelCommand>, Task<string?>>? submit = null)
    {
        this.session = session;
        Selection = selection;
        Units = units;
        this.submit = submit ?? Direct;
    }

    public SelectionService Selection { get; }
    public UnitDisplayService Units { get; }
    public Session Session => session;
    public PhysicalModel Model => session.Document;

    /// <summary>Why the model cannot be edited now, or null.</summary>
    public string? LockReason => Model.Imported != null ? "The imported mesh is read-only."
        : session.Locked ? "The model is locked by its results. Unlock it to edit. The results then become stale." : null;

    /// <summary>Runs the commands as one undo step. Returns the error, or null.</summary>
    public Task<string?> Submit(ImmutableArray<IModelCommand> commands) => submit(commands);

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
