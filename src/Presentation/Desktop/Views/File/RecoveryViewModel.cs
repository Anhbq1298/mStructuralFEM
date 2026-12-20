using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using System.Collections.Immutable;
using System.IO;

namespace Structural.Hosts.Desktop;

/// <summary>Lists models left by a program that did not close normally. Opens or deletes them.</summary>
internal sealed class RecoveryViewModel : DialogViewModelBase
{
    private readonly RecoveryStore store;
    private readonly Func<EditorStart, DocumentViewModel> open;
    private RecoveryEntry? selected;
    private RecoveryEntry? confirming;

    public RecoveryViewModel(FormContext context, RecoveryStore store, Func<EditorStart, DocumentViewModel> open) : base(context)
    {
        this.store = store;
        this.open = open;
        RestoreCommand = new AsyncRelayCommand(Restore, () => Selected != null);
        DiscardCommand = new RelayCommand(Discard, () => Selected != null);
        Refresh();
    }

    public override bool HasDraft => false;
    public override string Help => "These models had unsaved changes when the program ended. Restore opens one in its own window. It is still unsaved until you save it. Close keeps the list for the next start.";
    public IReadOnlyList<RecoveryEntry> Rows { get; private set; } = [];
    public IAsyncRelayCommand RestoreCommand { get; }
    public IRelayCommand DiscardCommand { get; }

    public RecoveryEntry? Selected
    {
        get => selected;
        set
        {
            if (!SetProperty(ref selected, value)) return;
            confirming = null;
            RestoreCommand.NotifyCanExecuteChanged();
            DiscardCommand.NotifyCanExecuteChanged();
        }
    }

    protected override ImmutableArray<IModelCommand> Commands() => [];

    private void Refresh()
    {
        Rows = store.Abandoned();
        OnPropertyChanged(nameof(Rows));
        Selected = Rows.FirstOrDefault();
    }

    private async Task Restore()
    {
        var entry = Selected!;
        try
        {
            var model = await Task.Run(() => store.Read(entry));
            var document = open(new(new Session(model) { LockAfterAnalysis = true }, entry.Name, entry.Source, true));
            // The new window keeps its own copy before this one goes.
            if (!await document.Autosave())
            {
                Say($"Opened {entry.Name}. Its old copy stays, because a new one could not be written.", true);
                return;
            }
            store.Discard(entry);
            Say($"Opened {entry.Name}.");
            Refresh();
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            Say($"{entry.Name} cannot be read. {error.Message}", true);
        }
    }

    private void Discard()
    {
        if (confirming != Selected)
        {
            confirming = Selected;
            Say($"Press Delete again to remove {Selected!.Name} for good.");
            return;
        }
        store.Discard(Selected!);
        Say("Deleted.");
        Refresh();
    }
}
