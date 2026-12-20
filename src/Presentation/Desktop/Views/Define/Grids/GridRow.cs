namespace Structural.Hosts.Desktop;

/// <summary>One grid line. A row without a label and an ordinate is dropped.</summary>
internal sealed record GridRow(TextField Label, NumericField Ordinate, FlagField AtEnd)
{
    public bool IsBlank => string.IsNullOrWhiteSpace(Label.Text) && Ordinate.Value == null;
    public bool IsHalf => !IsBlank && (string.IsNullOrWhiteSpace(Label.Text) || Ordinate.Value == null);
}
