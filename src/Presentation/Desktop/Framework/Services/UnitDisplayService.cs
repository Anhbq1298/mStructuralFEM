using System.Globalization;

namespace Structural.Hosts.Desktop;

/// <summary>Converts stored SI values to the display units. Changing the units never changes a stored value.</summary>
internal sealed class UnitDisplayService
{
    public static IReadOnlyList<UnitSet> Sets { get; } =
        [new("kN", 3, "m", 0), new("N", 0, "m", 0), new("kN", 3, "mm", -3), new("N", 0, "mm", -3)];

    private UnitSet current = Sets[0];
    public event Action? Changed;

    public UnitSet Current
    {
        get => current;
        set
        {
            if (current == value) return;
            current = value;
            Changed?.Invoke();
        }
    }

    // Multiplying or dividing by a whole power of ten rounds once, so 700 mm is stored as 0.7 m exactly.
    private double Scale(double value, Dimension d, int way)
    {
        if (d.Angle) return way > 0 ? value * Math.PI / 180 : value * 180 / Math.PI;
        int exponent = way * (current.ForceExponent * d.Force + current.LengthExponent * d.Length);
        double power = 1;
        for (int i = 0; i < Math.Abs(exponent); i++) power *= 10;
        return exponent < 0 ? value / power : value * power;
    }

    public string Symbol(Dimension d)
    {
        if (d.Angle) return "deg";
        string length = Math.Abs(d.Length) switch
        {
            0 => "",
            1 => current.LengthName,
            2 => current.LengthName + "\u00B2",
            _ => current.LengthName + "\u00B3"
        };
        return (d.Force, d.Length) switch
        {
            (0, 0) => "",
            (0, _) => length,
            (_, 0) => current.ForceName,
            (_, > 0) => $"{current.ForceName}\u00B7{length}",
            _ => $"{current.ForceName}/{length}"
        };
    }

    /// <summary>A stored value in display units.</summary>
    public double Convert(double si, Dimension d) => Scale(si, d, -1);

    public string Format(double si, Dimension d) => Scale(si, d, -1).ToString("G10", CultureInfo.CurrentCulture);

    public double? Parse(string text, Dimension d) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) && double.IsFinite(Scale(value, d, 1)) ? Scale(value, d, 1) : null;
}
