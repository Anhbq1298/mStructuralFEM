using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>The automatic or fixed number of output stations, read the same way by every form.</summary>
internal sealed class StationFields
{
    public const string Note = "Automatic reports 2 places on an element without load along it and 9 on a loaded one. " +
        "Every point load adds a place on each side of it.";

    public StationFields(UnitDisplayService units)
    {
        Mode = new("Output stations", [new("Automatic", false), new("Fixed number", true)]);
        Count = new("Number of stations", Dimension.None, units,
            v => OutputStations.Allows(v) ? null : $"Enter a whole number from {OutputStations.Minimum} to {OutputStations.Maximum}.");
        Mode.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChoiceField.Selected)) Count.IsEnabled = IsFixed;
        };
        Count.IsEnabled = false;
    }

    public ChoiceField Mode { get; }
    public NumericField Count { get; }
    private bool IsFixed => Mode.Get<bool>();

    /// <summary>Why the number cannot be applied, or null.</summary>
    public string? Error => Mode.IsEdited && IsFixed && Count.Value == null ? "Enter the number of stations." : null;

    public static object? ModeOf(FrameObject frame) => FrameSettings.Of(frame).Stations != null;

    public static object? CountOf(FrameObject frame) => (double?)FrameSettings.Of(frame).Stations?.Count;

    /// <summary>The draft for one frame. Null is automatic. A frame keeps its own value where nothing was edited.</summary>
    public OutputStations? For(OutputStations? own)
    {
        if (!Mode.IsEdited && !Count.IsEdited || Mode.Value == null) return own;
        return !IsFixed ? null : Count.Value is { } count ? new((int)count) : own;
    }
}
