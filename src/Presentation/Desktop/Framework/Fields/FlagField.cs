namespace Structural.Hosts.Desktop;

/// <summary>A check box. Null means the selected objects differ.</summary>
internal sealed class FlagField : DraftField
{
    private bool? state;

    public FlagField(string label, bool? initial = false) : base(label) => Load([initial], false);

    public bool? IsChecked
    {
        get => state;
        set
        {
            if (state == value) return;
            state = value;
            OnPropertyChanged();
            MarkEdited();
        }
    }

    public bool For(bool own) => IsEdited ? state == true : own;

    protected override void Show(object? value)
    {
        state = (bool?)value;
        OnPropertyChanged(nameof(IsChecked));
    }
}
