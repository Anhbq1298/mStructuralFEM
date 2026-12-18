namespace Structural.Core.Domain;

public sealed record SectionModifiers(double? A, double? As2, double? As3, double? J, double? I22,
    double? I33, double? F11, double? F22, double? F12, double? M11, double? M22, double? M12,
    double? V13, double? V23, double? Mass, double? Weight);
