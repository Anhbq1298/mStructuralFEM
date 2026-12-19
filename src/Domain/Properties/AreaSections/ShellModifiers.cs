namespace Structural.Core.Domain;

public sealed record ShellModifiers(double F11 = 1, double F22 = 1, double F12 = 1, double M11 = 1, double M22 = 1,
    double M12 = 1, double V13 = 1, double V23 = 1, double Mass = 1, double Weight = 1)
{
    public static ShellModifiers One { get; } = new();

    public double[] Components() => [F11, F22, F12, M11, M22, M12, V13, V23, Mass, Weight];

    // Object and section factors multiply. Each is applied once.
    public ShellModifiers Combine(ShellModifiers? other) => other == null ? this : new(F11 * other.F11, F22 * other.F22,
        F12 * other.F12, M11 * other.M11, M22 * other.M22, M12 * other.M12, V13 * other.V13, V23 * other.V23,
        Mass * other.Mass, Weight * other.Weight);

    // The current shell formulations scale membrane and bending stiffness as a whole.
    public bool IsIsotropic() => F11 == F22 && F22 == F12 && M11 == M22 && M22 == M12 && V13 == 1 && V23 == 1;
}
