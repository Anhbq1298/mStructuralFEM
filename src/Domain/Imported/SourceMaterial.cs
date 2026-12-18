namespace Structural.Core.Domain;

public sealed record SourceMaterial(string? Kind, double? EPa, double? Poisson, double? ThermalExpansion,
    double? WeightNPerM3, double? FcPa, double? FyPa, double? FuPa);
