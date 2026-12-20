namespace Structural.Hosts.Desktop;

/// <summary>A choice from a list. Each option pairs a title with its stored value.</summary>
internal sealed class ChoiceField : DraftField
{
    private readonly bool required;
    private IReadOnlyList<Option> options;
    private Option? selected;

    public ChoiceField(string label, IReadOnlyList<Option> options, object? initial = null, bool required = true) : base(label)
    {
        this.options = options;
        this.required = required;
        Load([initial], false);
    }

    // Stands for "no value" in a list, because an option always has a value.
    public static object None { get; } = new();

    public IReadOnlyList<Option> Options
    {
        get => options;
        set
        {
            if (options.SequenceEqual(value)) return;
            var kept = selected?.Value;
            options = value;
            OnPropertyChanged();
            selected = options.FirstOrDefault(o => Equals(o.Value, kept));
            OnPropertyChanged(nameof(Selected));
            Error = required && options.Count == 0 ? "Define one first." : selected == null && kept != null ? "The earlier choice no longer exists." : null;
        }
    }

    public Option? Selected
    {
        get => selected;
        set
        {
            if (Equals(selected, value) || value == null) return;
            selected = value;
            Error = null;
            OnPropertyChanged();
            MarkEdited();
        }
    }

    public object? Value => selected?.Value;

    public T? Get<T>() => Value is T value ? value : default;

    /// <summary>The chosen text, or null when None is chosen.</summary>
    public string? Name => Value as string;

    protected override void Show(object? value)
    {
        selected = options.FirstOrDefault(o => Equals(o.Value, value));
        Error = required && selected == null && options.Count == 0 ? "Define one first." : null;
        OnPropertyChanged(nameof(Selected));
    }
}
