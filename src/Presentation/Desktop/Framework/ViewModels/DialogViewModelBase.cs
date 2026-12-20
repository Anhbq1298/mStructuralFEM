using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Lifecycle shared by every form: draft, validation, lock, OK, Apply, Reset and Close.</summary>
internal abstract class DialogViewModelBase : ObservableObject, IDisposable
{
    private readonly List<DraftField> fields = [];
    private string message = "";
    private bool failed;
    private bool busy;
    protected bool Disposed { get; private set; }
    public string Summary { get; protected set; } = "";

    protected DialogViewModelBase(FormContext context)
    {
        Context = context;
        OkCommand = new AsyncRelayCommand(async () =>
        {
            if (await Commit()) CloseRequested?.Invoke();
        }, () => CanCommit);
        ApplyCommand = new AsyncRelayCommand(Commit, () => CanCommit);
        ResetCommand = new RelayCommand(Reset);
        CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
        Context.Units.Changed += UnitsChanged;
        Context.LockChanged += Update;
    }

    public event Action? CloseRequested;
    /// <summary>Asks the window to show another form on top and to wait for it.</summary>
    public event Action<DefinitionRequest>? FormRequested;
    public FormContext Context { get; }
    public IAsyncRelayCommand OkCommand { get; }
    public IAsyncRelayCommand ApplyCommand { get; }
    public IRelayCommand ResetCommand { get; }
    public IRelayCommand CloseCommand { get; }

    /// <summary>Meaning of the fields, signs and what a commit replaces.</summary>
    public abstract string Help { get; }

    public string Message
    {
        get => message;
        private set => SetProperty(ref message, value);
    }

    public bool Failed
    {
        get => failed;
        private set => SetProperty(ref failed, value);
    }

    /// <summary>Why OK and Apply are disabled, or null.</summary>
    public virtual string? Blocked => Context.LockReason ?? (fields.Any(f => f.IsEnabled && f.Error != null) ? "Correct the marked fields." : null);

    /// <summary>False for a list that opens other forms and has nothing to commit itself.</summary>
    public virtual bool HasDraft => true;

    protected bool Busy => busy;

    public bool CanCommit => !busy && Blocked == null;

    protected IReadOnlyList<DraftField> Fields => fields;

    protected T Add<T>(T field) where T : DraftField
    {
        fields.Add(field);
        field.Edited += OnEdited;
        return field;
    }

    private void OnEdited()
    {
        FieldEdited();
        Update();
    }

    protected void Remove(DraftField field)
    {
        field.Edited -= OnEdited;
        fields.Remove(field);
    }

    protected virtual void FieldEdited() { }

    protected abstract ImmutableArray<IModelCommand> Commands();

    protected virtual string Done => "Saved.";

    protected virtual string Unchanged => "Nothing changed.";

    protected virtual void Committed() { }

    public virtual void Reset()
    {
        foreach (var field in fields) field.Reset();
        FieldEdited();
        Say("");
        Update();
    }

    protected void Show(DefinitionRequest form) => FormRequested?.Invoke(form);

    protected void Say(string text, bool error = false)
    {
        Failed = error;
        Message = text;
    }

    protected virtual void Update()
    {
        OnPropertyChanged(nameof(Blocked));
        OnPropertyChanged(nameof(CanCommit));
        OkCommand.NotifyCanExecuteChanged();
        ApplyCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Runs the draft as one undo step. The session checks the lock again.</summary>
    public async Task<bool> Commit()
    {
        if (!CanCommit) return false;
        busy = true;
        Update();
        try
        {
            var commands = Commands();
            if (commands.IsEmpty)
            {
                Say(Unchanged);
                return true;
            }
            var outcome = await Context.Apply(commands);
            if (outcome.Result != EditOutcome.State.Committed)
            {
                if (outcome.Result == EditOutcome.State.RefreshFailed) Committed();
                Say(outcome.Message!, true);
                return false;
            }
            string done = Done;
            Committed();
            Say(done);
            return true;
        }
        catch (InvalidDataException error)
        {
            Say(error.Message, true);
            return false;
        }
        finally
        {
            busy = false;
            Update();
        }
    }

    private void UnitsChanged()
    {
        foreach (var field in fields) field.UnitsChanged();
        UnitsRefreshed();
    }

    protected virtual void UnitsRefreshed() { }

    public virtual void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        foreach (var field in fields) field.Edited -= OnEdited;
        FormRequested = null;
        CloseRequested = null;
        Context.Units.Changed -= UnitsChanged;
        Context.LockChanged -= Update;
    }
}
