namespace Structural.Hosts.Desktop;

/// <summary>A name.</summary>
internal sealed class TextField : DraftField
{
    private string text = "";

    private readonly bool optional;

    public TextField(string label, string initial = "", bool optional = false) : base(label)
    {
        this.optional = optional;
        Load([initial], false);
    }

    public string Text
    {
        get => text;
        set
        {
            if (text == value) return;
            text = value;
            Error = !optional && string.IsNullOrWhiteSpace(value) ? "Enter a name." : null;
            OnPropertyChanged();
            MarkEdited();
        }
    }

    protected override void Show(object? value)
    {
        text = (string?)value ?? "";
        OnPropertyChanged(nameof(Text));
    }
}
