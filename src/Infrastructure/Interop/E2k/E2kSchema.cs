using Structural.Core.Domain;

namespace Structural.Application.Interop.E2k;

/// <summary>Spellings shared by the reader and the writer. The writer uses only spellings the reader accepts.</summary>
internal static class E2kSchema
{
    public const string Version = "22.7.0";
    public const string Rectangle = "Concrete Rectangular";
    public const string Floor = "FLOOR";

    // Saved by ETABS 22.7. Earlier exports from this project used WALL, which the reader still accepts.
    public const string Wall = "PANEL";
    public const string OldWall = "WALL";

    public static readonly string[] Restraints = ["UX", "UY", "UZ", "RX", "RY", "RZ"];
    public static readonly string[] Releases = ["P", "V2", "V3", "T", "M2", "M3"];
    public static readonly string[] FrameModifiers = ["AMOD", "A2MOD", "A3MOD", "JMOD", "I2MOD", "I3MOD", "MMOD", "WMOD"];
    public static readonly string[] ShellModifiers =
        ["F11MOD", "F22MOD", "F12MOD", "M11MOD", "M22MOD", "M12MOD", "V13MOD", "V23MOD", "MMOD", "WMOD"];

    public static readonly (LoadPatternType Type, string Text, bool Exact)[] Patterns =
    [
        (LoadPatternType.Dead, "Dead", true), (LoadPatternType.SuperDead, "Super Dead", true),
        (LoadPatternType.Live, "Live", true), (LoadPatternType.Wind, "Wind", true),
        (LoadPatternType.Seismic, "Seismic", true), (LoadPatternType.Notional, "Notional", true),
        (LoadPatternType.Other, "Other", true),
        (LoadPatternType.ReducibleLive, "Live", false), (LoadPatternType.RoofLive, "Live", false),
        (LoadPatternType.Snow, "Other", false)
    ];
}
