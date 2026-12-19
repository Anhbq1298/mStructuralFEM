using System.Globalization;

namespace Structural.Hosts.Desktop;

/// <summary>Converts stored SI values to the display units. Changing the units never changes a stored value.</summary>
internal sealed class UnitDisplayService
{
    public static IReadOnlyList<UnitSet> Sets { get; } =
        [new("kN", 1000, "m", 1), new("N", 1, "m", 1), new("kN", 1000, "mm", 0.001), new("N", 1, "mm", 0.001)];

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

    public double Factor(Dimension d) =>
        d.Angle ? Math.PI / 180 : Math.Pow(current.Force, d.Force) * Math.Pow(current.Length, d.Length);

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

    public string Format(double si, Dimension d) => (si / Factor(d)).ToString("G10", CultureInfo.CurrentCulture);

    public double? Parse(string text, Dimension d) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) && double.IsFinite(value) ? value * Factor(d) : null;
}
