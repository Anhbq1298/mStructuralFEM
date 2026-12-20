namespace Structural.Core.Domain;

/// <summary>A document is written at the lowest version that can hold it. Version 3 adds the optional fields below.</summary>
public static class PhysicalSchema
{
    public const int Latest = 3;

    public static int VersionFor(PhysicalModel model)
    {
        var d = model.Definitions;
        bool extended = !d.Diaphragms.IsDefault || !d.LinkProperties.IsDefault || !d.Grids.IsDefault || !d.Groups.IsDefault ||
            !d.LoadSets.IsDefault || !d.Spectra.IsDefault || !d.Cases.IsDefault || !d.Combinations.IsDefault || d.PDelta != null || d.Mesh != null || !d.Names.IsDefault ||
            d.LoadPatterns.Any(p => p.Type == LoadPatternType.Other) ||
            d.MassSource is { Loads.IsDefault: false } || model.Loads != null ||
            d.Materials.Any(m => m.Color != null) || d.FrameSections.Any(s => s.Color != null || s.Modifiers != null || s.Behavior != FrameBehavior.Frame) ||
            d.ShellSections.Any(s => s.Color != null || s.Modifiers != null || s.Distribution != null) ||
            model.Objects().Any(o => o.Metadata != null) ||
            model.Points.Any(p => p.Springs != null || p.Mass != null) ||
            model.Frames.Any(f => f.MassModifier != null || f.WeightModifier != null) ||
            model.Areas.Any(a => a.Role == AreaRole.Opening || a.LocalAxisDegrees != null ||
                !a.Modifiers.IsIsotropic() || a.Modifiers.Mass != 1 || a.Modifiers.Weight != 1);
        return extended ? Latest : 2;
    }
}
