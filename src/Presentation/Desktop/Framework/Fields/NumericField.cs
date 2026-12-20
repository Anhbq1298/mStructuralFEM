namespace Structural.Hosts.Desktop;

/// <summary>A number stored in SI and typed in display units.</summary>
internal sealed class NumericField : DraftField
{
    private readonly UnitDisplayService units;
    private readonly Dimension dimension;
    private readonly Func<double, string?>? check;
    private readonly bool optional;
    private string text = "";

    public NumericField(string label, Dimension dimension, UnitDisplayService units, Func<double, string?>? check = null,
        bool optional = false, double? initial = null) : base(label)
    {
        this.dimension = dimension;
        this.units = units;
        this.check = check;
        this.optional = optional;
        Load([initial], false);
    }

    public double? Value { get; private set; }
    public string Unit => units.Symbol(dimension);

    public string Text
    {
        get => text;
        set
        {
            if (text == value) return;
            text = value;
            OnPropertyChanged();
            Value = units.Parse(value, dimension);
            Error = string.IsNullOrWhiteSpace(value) ? optional ? null : "Enter a number."
                : Value is { } number ? check?.Invoke(number) : "Enter a finite number.";
            MarkEdited();
        }
    }

    /// <summary>The draft value if the user changed it, otherwise the object's own value.</summary>
    public double? For(double? own) => IsEdited ? Value : own;

    protected override void Show(object? value)
    {
        Value = (double?)value;
        text = Value is { } number ? units.Format(number, dimension) : "";
        OnPropertyChanged(nameof(Text));
    }

    // An invalid entry stays as typed.
    public override void UnitsChanged()
    {
        OnPropertyChanged(nameof(Unit));
        if (Value is not { } number) return;
        text = units.Format(number, dimension);
        OnPropertyChanged(nameof(Text));
    }

    public static string? Positive(double v) => v > 0 ? null : "Enter a value above zero.";
    public static string? Nonnegative(double v) => v >= 0 ? null : "Enter zero or more.";
    public static string? Fraction(double v) => v is >= 0 and <= 1 ? null : "Enter a value from 0 to 1.";
}
