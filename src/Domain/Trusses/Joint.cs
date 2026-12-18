namespace Structural.Core.Domain;

public record Joint(int Id, double X, double Y, double Z, bool UX = false, bool UY = false, bool UZ = false, double Fx = 0, double Fy = 0, double Fz = 0);
