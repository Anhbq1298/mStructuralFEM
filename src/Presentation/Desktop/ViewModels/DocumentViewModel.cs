using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Application.Files;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using System.IO;

namespace Structural.Hosts.Desktop;

/// <summary>One open document: its name, edits, undo, saving and recovery copy.</summary>
internal sealed class DocumentViewModel : ObservableObject, IDisposable
{
    private readonly OperationViewModel operation;
    private readonly IEditorWindows windows;
    private readonly ModelDocuments files;
    private readonly RecoveryWriter? recovery;
    private DocVersion saved;

    public DocumentViewModel(EditorStart start, OperationViewModel operation, IEditorWindows windows, ModelDocuments files, IRecoveryCopy? recovery = null)
    {
        this.operation = operation;
        this.windows = windows;
        this.files = files;
        this.recovery = recovery == null ? null : new(recovery);
        Session = start.Session;
        Api = new(Session);
        Name = start.Name;
        Destination = start.Destination;
        saved = start.Unsaved ? default : Session.Document.Version;
        RetryCommand = new AsyncRelayCommand(() => operation.Run(_ => Present(null)), () => NeedsRefresh && operation.IsIdle);
        UndoCommand = new AsyncRelayCommand(() => Navigate(false), () => CanEdit && Session.History.CanUndo);
        RedoCommand = new AsyncRelayCommand(() => Navigate(true), () => CanEdit && Session.History.CanRedo);
        SaveCommand = new AsyncRelayCommand(Save, () => operation.IsIdle);
        SaveAsCommand = new AsyncRelayCommand(SaveAs, () => operation.IsIdle);
        operation.Changed += Announce;
    }

    public Session Session { get; }
    public StructuralModel Api { get; }
    public PhysicalModel Model => Session.Document;
    public const string RefreshWarning = "Edit applied. The view could not refresh.";
    public bool NeedsRefresh { get; private set; }
    public bool CanEdit => operation.IsIdle && !IsImported && !Session.Locked && !NeedsRefresh;
    public IAsyncRelayCommand RetryCommand { get; }
    public bool IsImported => Model.Imported != null;
    public string Name { get; private set; }
    public string? Destination { get; private set; }
    public bool IsDirty => saved != Model.Version;

    /// <summary>Unsaved changes or a running recovery write must be dealt with before the window closes.</summary>
    public bool HasPendingWork => IsDirty || recovery?.IsWriting == true;

    public string Heading => Name + (IsDirty ? "  *" : "");
    public string Title => "mStructural   /   " + Heading;
    public string Counts => $"Physical model    /    {Model.Points.Length} points    \u00B7    {Model.Frames.Length} frames    \u00B7    {Model.Areas.Length} areas    /    SI";

    /// <summary>Shows the new model and selects the given object, or keeps the selection.</summary>
    public Func<ObjectId?, CancellationToken, Task> Refresh { get; set; } = (_, _) => Task.CompletedTask;

    public IAsyncRelayCommand UndoCommand { get; }
    public IAsyncRelayCommand RedoCommand { get; }
    public IAsyncRelayCommand SaveCommand { get; }
    public IAsyncRelayCommand SaveAsCommand { get; }

    /// <summary>Runs edits off the UI thread as one undo step. Selects the last object they drew. Returns the error, or null.</summary>
    public Task<string?> Submit(ImmutableArray<IModelCommand> batch) => Submit((_, _) => batch);

    /// <summary>The batch is made from the current model inside the same operation.</summary>
    public async Task<string?> Submit(Func<PhysicalModel, CancellationToken, ImmutableArray<IModelCommand>> make) =>
        (await Apply(make)).Message;

    public async Task<EditOutcome> Apply(Func<PhysicalModel, CancellationToken, ImmutableArray<IModelCommand>> make)
    {
        if (operation.IsBusy) return new(EditOutcome.State.Rejected, "Wait until the current operation ends.");
        if (NeedsRefresh) return new(EditOutcome.State.Rejected, RefreshWarning);
        var outcome = new EditOutcome(EditOutcome.State.Cancelled, "Cancelled");
        await operation.Run(async token =>
        {
            ObjectId? drawn;
            try
            {
                drawn = await Task.Run(() => Execute(make, token), token);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                outcome = new(EditOutcome.State.Rejected, failure.Message);
                throw;
            }
            await Present(drawn);
            outcome = NeedsRefresh ? new(EditOutcome.State.RefreshFailed, RefreshWarning)
                : new(EditOutcome.State.Committed);
        });
        return outcome;
    }

    private async Task Present(ObjectId? preferred)
    {
        try
        {
            await Refresh(preferred, CancellationToken.None);
            NeedsRefresh = false;
        }
        catch (Exception)
        {
            NeedsRefresh = true;
            operation.Status = RefreshWarning;
        }
    }

    private ObjectId? Execute(Func<PhysicalModel, CancellationToken, ImmutableArray<IModelCommand>> make, CancellationToken token)
    {
        var known = Model.Objects().Select(o => o.Id).ToHashSet();
        var batch = make(Model, token);
        Api.Execute(batch, token);
        var now = Model.Objects().Select(o => o.Id).ToHashSet();
        return batch.OfType<ModelCommand>().Select(c => (ObjectId?)c.Target).LastOrDefault(id => now.Contains(id!.Value) && !known.Contains(id.Value));
    }

    private Task Navigate(bool forward) => operation.Run(_ =>
    {
        if (forward) Api.Redo();
        else Api.Undo();
        return Present(null);
    });

    public Task Save() => Destination == null ? SaveAs() : SaveTo(Destination);

    private Task SaveAs() => windows.AskSave("Physical model|*.mstructural", ".mstructural") is { } file ? SaveTo(file) : Task.CompletedTask;

    public Task SaveTo(string file) => operation.Run(async token =>
    {
        var model = Model;
        Name = await Task.Run(() => files.Save(file, model, token), token);
        Destination = file;
        // Set before waiting, so that the timer starts no new copy of a saved model.
        saved = model.Version;
        operation.Status = "Saved " + file;
        try
        {
            if (recovery != null) await recovery.Clear();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            operation.Status += ". The recovery copy was not removed. " + error.Message;
        }
    });

    /// <summary>Writes the recovery copy when there is something new to keep. Runs beside other work, because a model never changes.
    /// True when the copy holds the model as it was at the call.</summary>
    public async Task<bool> Autosave()
    {
        if (recovery == null || !IsDirty) return false;
        try
        {
            return await recovery.Save(Model, Name, Destination);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            operation.Status = "The recovery copy was not written. " + error.Message;
            return false;
        }
    }

    /// <summary>Stops a running recovery write and removes the copy. Await it before the window closes.</summary>
    public async Task EndRecovery()
    {
        if (recovery == null) return;
        try
        {
            await recovery.End();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            operation.Status = "The recovery copy was not removed. " + error.Message;
        }
    }

    /// <summary>Asks about unsaved changes. False means the window must stay open.</summary>
    public async Task<bool> MayClose()
    {
        if (!IsDirty) return true;
        switch (windows.AskUnsaved(Name))
        {
            case UnsavedChoice.Discard:
                return true;
            case UnsavedChoice.Save:
                await Save();
                return !IsDirty;
            default:
                return false;
        }
    }

    public void Announce()
    {
        foreach (var property in new[] { nameof(NeedsRefresh), nameof(CanEdit), nameof(Heading), nameof(Title), nameof(Counts), nameof(IsDirty) }) OnPropertyChanged(property);
        foreach (var command in new[] { RetryCommand, UndoCommand, RedoCommand, SaveCommand, SaveAsCommand }) command.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        operation.Changed -= Announce;
        recovery?.Dispose();
    }
}
