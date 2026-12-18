namespace Structural.Core.Domain;

[Flags]
public enum Restraint { Free = 0, U1 = 1, U2 = 2, U3 = 4, R1 = 8, R2 = 16, R3 = 32, Fixed = 63 }
