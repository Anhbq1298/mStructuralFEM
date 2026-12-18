using Structural.Core.Domain;
namespace Structural.Analysis.Elements;

public static class ThinShell
{
    // Global discrete Kirchhoff triangle. Interpolate in-plane slopes at six
    // points then integrate the three linear curvatures at the area quadrature points.
    public static double[,] Matrix(V3 a, V3 b, WallTriangle p)
    {
        var km = Elements.Membrane(a, b, p.Material, p.Thickness * p.MembraneScale);
        if (p.Bending == 0) return km;
        var k = new double[18, 18];
        for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++) k[6 * (i / 3) + i % 3, 6 * (j / 3) + j % 3] = km[i, j];
        var u = a.Unit(); var normal = a.Cross(b).Unit(); var v = normal.Cross(u);
        double l = a.Length(), x = b.Dot(u), y = b.Dot(v);
        double[] gx = [-1 / l, 1 / l, 0], gy = [(x / l - 1) / y, -x / (l * y), 1 / y];
        V3[] pos = [default, a, b];
        var sx = new double[6, 18]; var sy = new double[6, 18];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
        {
            sx[i, 6 * i + 3 + j] = -v[j]; sy[i, 6 * i + 3 + j] = u[j];
        }
        for (int i = 0; i < 3; i++)
        {
            int j = (i + 1) % 3;
            var edge = pos[j] - pos[i]; double length = edge.Length();
            double tx = edge.Dot(u) / length, ty = edge.Dot(v) / length;
            for (int d = 0; d < 18; d++)
            {
                double dx = sx[i, d] + sx[j, d], dy = sy[i, d] + sy[j, d];
                double jump = d % 6 < 3 ? normal[d % 6] * (d / 6 == i ? -1 : d / 6 == j ? 1 : 0) : 0;
                double correction = 1.5 * jump / length - .75 * (tx * dx + ty * dy);
                sx[i + 3, d] = dx * .5 + tx * correction; sy[i + 3, d] = dy * .5 + ty * correction;
            }
        }
        double nu = p.Material.Nu;
        double scale = p.Material.E * Math.Pow(p.Thickness, 3) * p.Bending * l * y / (72 * (1 - nu * nu));
        for (int q = 0; q < 3; q++)
        {
            double Bary(int i) => q == i ? 2d / 3 : 1d / 6;
            var ex = new double[18]; var ey = new double[18]; var shear = new double[18];
            for (int i = 0; i < 6; i++)
            {
                int j = i % 3, m = (j + 1) % 3;
                double Gradient(double[] g) => i < 3 ? (4 * Bary(j) - 1) * g[j] : 4 * (Bary(j) * g[m] + Bary(m) * g[j]);
                double dx = Gradient(gx), dy = Gradient(gy);
                for (int d = 0; d < 18; d++)
                {
                    ex[d] += dx * sx[i, d]; ey[d] += dy * sy[i, d]; shear[d] += dx * sy[i, d] + dy * sx[i, d];
                }
            }
            for (int i = 0; i < 18; i++) for (int j = 0; j <= i; j++)
                k[j, i] = k[i, j] += scale * (ex[i] * ex[j] + ey[i] * ey[j] + nu * (ex[i] * ey[j] + ex[j] * ey[i]) + (1 - nu) * .5 * shear[i] * shear[j]);
        }
        return k;
    }
}
