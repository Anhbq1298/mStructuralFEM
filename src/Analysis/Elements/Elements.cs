using Structural.Core.Domain;
namespace Structural.Analysis.Elements;

public static class Elements
{
    static void Check(Elastic m)
    {
        if (!(m.E > 0 && m.Nu > -1 && m.Nu < .5 && m.WeightDensity >= 0 && double.IsFinite(m.E + m.WeightDensity))) throw new InvalidDataException("Invalid elastic material.");
    }
    // Sum independent strain energies. Axes are local rows, external DOFs are global.
    public static V3[] Axes(V3 span, double angle = 0)
    {
        var x = span.Unit();
        var up = Conventions.IsVertical(x) ? new V3(1, 0, 0) : new V3(0, 0, 1);
        var y = (up - x * up.Dot(x)).Unit();
        var z = x.Cross(y);
        return [x, y * Math.Cos(angle) - z * (-Math.Sin(angle)), z * Math.Cos(angle) - y * Math.Sin(angle)];
    }
    internal static void ValidateFrame(Elastic m, double b, double h, FrameFactors mods)
    {
        Check(m);
        if (!(b > 0 && h > 0 && double.IsFinite(b * h))) throw new InvalidDataException("Invalid rectangle.");
        if (!new[] { mods.Axial, mods.Torsion, mods.Iy, mods.Iz, mods.ShearY, mods.ShearZ }.All(x => x > 0 && double.IsFinite(x)) || !double.IsFinite(mods.Angle))
            throw new InvalidDataException("Invalid frame modifiers.");
    }

    internal static double Torsion(double b, double h)
    {
        double t = Math.Min(b, h), w = Math.Max(b, h), ratio = t / w;
        return w * t * t * t * (1d / 3 - .21 * ratio * (1 - Math.Pow(ratio, 4) / 12));
    }

    public static double[,] Beam(V3 span, Elastic m, double b, double h, FrameFactors? factors = null)
    {
        var mods = factors ?? new FrameFactors();
        ValidateFrame(m, b, h, mods);
        double l = span.Length(), g = m.E / (2 * (1 + m.Nu)), area = b * h;
        var axes = Axes(span, mods.Angle);
        var k = new double[12, 12];
        void Energy(double coefficient, params (int d, double value)[] terms)
        {
            var v = new double[12];
            foreach (var (d, value) in terms) for (int i = 0; i < 3; i++) v[d - d % 3 + i] += axes[d % 3][i] * value;
            for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) k[i, j] += coefficient * v[i] * v[j];
        }
        double torsion = Torsion(b, h);
        Energy(m.E * area * mods.Axial / l, (0, -1), (6, 1)); Energy(g * torsion * mods.Torsion / l, (3, -1), (9, 1));
        void Bend(int d, int r, int sign, double ei)
        {
            double shear = 12 * ei / (g * (5d / 6) * area * (d == 1 ? mods.ShearY : mods.ShearZ) * l * l);
            if (mods.ReleaseI)
            {
                Energy(12 * ei / (l * l * l * (4 + shear)), (d, 1), (d + 6, -1), (r + 6, sign * l));
                return;
            }
            Energy(ei / l, (r, -1), (r + 6, 1));
            Energy(12 * ei / (l * l * l * (1 + shear)), (d, 1), (d + 6, -1), (r, sign * l / 2), (r + 6, sign * l / 2));
        }
        Bend(1, 5, 1, m.E * area * h * h * mods.Iz / 12); Bend(2, 4, -1, m.E * area * b * b * mods.Iy / 12);
        return k;
    }
    public static double[,] Membrane(V3 a, V3 b, Elastic m, double thickness)
    {
        Check(m);
        if (!(thickness > 0 && double.IsFinite(thickness))) throw new InvalidDataException("Invalid thickness.");
        var u = a.Unit(); var v = a.Cross(b).Unit().Cross(u);
        double l = a.Length(), x = b.Dot(u), y = b.Dot(v);
        double[] dx = [-1 / l, 1 / l, 0], dy = [(x / l - 1) / y, -x / (l * y), 1 / y];
        var strain = new (double x, double y, double shear)[9];
        for (int i = 0; i < 9; i++)
        {
            int j = i / 3, d = i % 3;
            strain[i] = (dx[j] * u[d], dy[j] * v[d], dx[j] * v[d] + dy[j] * u[d]);
        }
        double nu = m.Nu, f = m.E * thickness * l * y / (2 * (1 - nu * nu));
        var k = new double[9, 9];
        for (int i = 0; i < 9; i++) for (int j = 0; j <= i; j++)
        {
            var p = strain[i]; var q = strain[j];
            k[i, j] = k[j, i] = f * (p.x * q.x + p.y * q.y + nu * (p.x * q.y + p.y * q.x) + (1 - nu) * p.shear * q.shear / 2);
        }
        return k;
    }
}
