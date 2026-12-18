namespace Structural.Core.Domain;

public record FrameFactors(double Axial = 1, double Torsion = 1, double Iy = 1, double Iz = 1, double ShearY = 1, double ShearZ = 1, double Angle = 0, bool ReleaseI = false);
