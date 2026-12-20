namespace Structural.Analysis.Elements;

public readonly record struct ShellForces(double F11, double F22, double F12,
    double M11, double M22, double M12, double V13, double V23)
{
    /// <summary>The same forces in axes turned from 1 toward 2.</summary>
    public ShellForces Turn(double degrees)
    {
        if (degrees == 0) return this;
        var (s, c) = Math.SinCos(degrees * Math.PI / 180);
        (double, double, double) Tensor(double x, double y, double xy) => (c * c * x + s * s * y + 2 * c * s * xy,
            s * s * x + c * c * y - 2 * c * s * xy, c * s * (y - x) + (c * c - s * s) * xy);
        var (f11, f22, f12) = Tensor(F11, F22, F12);
        var (m11, m22, m12) = Tensor(M11, M22, M12);
        return new(f11, f22, f12, m11, m22, m12, c * V13 + s * V23, c * V23 - s * V13);
    }
}
