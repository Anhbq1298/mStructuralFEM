using CommunityToolkit.Mvvm.ComponentModel;

namespace Structural.Hosts.Desktop;

/// <summary>One value of a draft. It knows the stored values, whether they differ, and whether the user changed it.</summary>
internal abstract class DraftField(string label) : ObservableObject
{
    private string? error;
    private bool enabled = true;
    private bool mixed;

    public event Action? Edited;
    public string Label { get; } = label;
    public bool IsEdited { get; private set; }

    public string? Error
    {
        get => error;
        protected set => SetProperty(ref error, value);
    }

    public bool IsEnabled
    {
        get => enabled;
        set => SetProperty(ref enabled, value);
    }

    public bool IsMixed
    {
        get => mixed;
        private set => SetProperty(ref mixed, value);
    }

    protected object?[] Stored { get; private set; } = [];

    /// <summary>Takes the stored values. An edited field keeps its draft unless the stored values changed under it.</summary>
    public bool Load(IEnumerable<object?> values, bool sameObjects)
    {
        object?[] next = [.. values.Distinct()];
        bool conflict = IsEdited && sameObjects && !next.SequenceEqual(Stored);
        Stored = next;
        if (IsEdited && !conflict) return false;
        Reset();
        return conflict;
    }

    public void Reset()
    {
        IsEdited = false;
        Error = null;
        IsMixed = Stored.Length > 1;
        Show(Stored.Length == 1 ? Stored[0] : null);
    }

    protected abstract void Show(object? value);

    public virtual void UnitsChanged() { }

    protected void MarkEdited()
    {
        IsEdited = true;
        IsMixed = false;
        Edited?.Invoke();
    }
}
