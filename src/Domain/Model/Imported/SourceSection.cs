namespace Structural.Core.Domain;

public sealed record SourceSection(string? Material, string? Shape, string? Modeling, double? WidthM,
    double? DepthM, double? ThicknessM, SectionModifiers Modifiers);
