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
        double nu = p.Material.Nu;
        double scale = p.Material.E * Math.Pow(p.Thickness, 3) * p.Bending * a.Length() * b.Dot(a.Cross(b).Unit().Cross(a.Unit())) / (72 * (1 - nu * nu));
        foreach (var (ex, ey, shear) in Curvatures(a, b))
        {
            for (int i = 0; i < 18; i++) for (int j = 0; j <= i; j++)
                k[j, i] = k[i, j] += scale * (ex[i] * ex[j] + ey[i] * ey[j] + nu * (ex[i] * ey[j] + ex[j] * ey[i]) + (1 - nu) * .5 * shear[i] * shear[j]);
        }
        return k;
    }

    private static IEnumerable<(double[], double[], double[])> Curvatures(V3 a, V3 b)
    {
        var u = a.Unit();
        var normal = a.Cross(b).Unit();
        var v = normal.Cross(u);
        double l = a.Length(), x = b.Dot(u), y = b.Dot(v);
        double[] gx = [-1 / l, 1 / l, 0], gy = [(x / l - 1) / y, -x / (l * y), 1 / y];
        V3[] pos = [default, a, b];
        var sx = new double[6, 18];
        var sy = new double[6, 18];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)
        {
            sx[i, 6 * i + 3 + j] = -v[j];
            sy[i, 6 * i + 3 + j] = u[j];
        }
        for (int i = 0; i < 3; i++)
        {
            int j = (i + 1) % 3;
            var edge = pos[j] - pos[i];
            double length = edge.Length();
            double tx = edge.Dot(u) / length, ty = edge.Dot(v) / length;
            for (int d = 0; d < 18; d++)
            {
                double dx = sx[i, d] + sx[j, d], dy = sy[i, d] + sy[j, d];
                double jump = d % 6 < 3 ? normal[d % 6] * (d / 6 == i ? -1 : d / 6 == j ? 1 : 0) : 0;
                double correction = 1.5 * jump / length - .75 * (tx * dx + ty * dy);
                sx[i + 3, d] = dx * .5 + tx * correction;
                sy[i + 3, d] = dy * .5 + ty * correction;
            }
        }
        for (int q = 0; q < 3; q++)
        {
            double Bary(int i) => q == i ? 2d / 3 : 1d / 6;
            var ex = new double[18];
            var ey = new double[18];
            var shear = new double[18];
            for (int i = 0; i < 6; i++)
            {
                int j = i % 3, m = (j + 1) % 3;
                double Gradient(double[] g) => i < 3 ? (4 * Bary(j) - 1) * g[j] : 4 * (Bary(j) * g[m] + Bary(m) * g[j]);
                double dx = Gradient(gx), dy = Gradient(gy);
                for (int d = 0; d < 18; d++)
                {
                    ex[d] += dx * sx[i, d];
                    ey[d] += dy * sy[i, d];
                    shear[d] += dx * sy[i, d] + dy * sx[i, d];
                }
            }
            yield return (ex, ey, shear);
        }
    }

    public static ShellForces Recover(V3 a, V3 b, WallTriangle panel, double[] u)
    {
        int width = panel.Bending == 0 ? 3 : 6;
        if (u.Length != width * 3) throw new InvalidDataException("Invalid shell displacement width.");
        var x = a.Unit();
        var normal = a.Cross(b).Unit();
        var y = normal.Cross(x);
        var up = double.Hypot(normal.X, normal.Y) <= Conventions.PanelOrientationTolerance
            ? new V3(0, 1, 0) : new V3(0, 0, 1);
        var one = up.Cross(normal).Unit();
        double c = one.Dot(x);
        double s = one.Dot(y);
        double length = a.Length();
        double bx = b.Dot(x);
        double by = b.Dot(y);
        double[] gx = [-1 / length, 1 / length, 0];
        double[] gy = [(bx / length - 1) / by, -bx / (length * by), 1 / by];
        double ex = 0, ey = 0, gamma = 0;
        for (int node = 0; node < 3; node++)
        {
            int start = node * width;
            var motion = new V3(u[start], u[start + 1], u[start + 2]);
            ex += gx[node] * motion.Dot(x);
            ey += gy[node] * motion.Dot(y);
            gamma += gx[node] * motion.Dot(y) + gy[node] * motion.Dot(x);
        }
        double nu = panel.Material.Nu;
        double t = panel.Thickness;
        double elastic = panel.Material.E / (1 - nu * nu);
        V3 Tensor(double xx, double yy, double xy) => new(
            c * c * xx + s * s * yy + 2 * c * s * xy,
            s * s * xx + c * c * yy - 2 * c * s * xy,
            c * s * (yy - xx) + (c * c - s * s) * xy);
        var force = Tensor(ex + nu * ey, ey + nu * ex, (1 - nu) * gamma / 2)
            * (elastic * t * panel.MembraneScale);
        double mx = 0, my = 0, twist = 0, vx = 0, vy = 0;
        if (panel.Bending > 0)
        {
            double rigidity = elastic * t * t * t * panel.Bending / 12;
            int q = 0;
            double Dot(double[] row)
            {
                double sum = 0;
                for (int d = 0; d < u.Length; d++) sum += row[d] * u[d];
                return sum;
            }
            foreach (var (xx, yy, xy) in Curvatures(a, b))
            {
                double dx = -rigidity * (Dot(xx) + nu * Dot(yy));
                double dy = -rigidity * (Dot(yy) + nu * Dot(xx));
                double dxy = -rigidity * (1 - nu) * Dot(xy) / 2;
                mx += dx / 3;
                my += dy / 3;
                twist += dxy / 3;
                // Three quadrature points form a half-scale triangle.
                vx += 2 * (gx[q] * dx + gy[q] * dxy);
                vy += 2 * (gx[q] * dxy + gy[q] * dy);
                q++;
            }
        }
        var moment = Tensor(mx, my, twist);
        return new(force.X, force.Y, force.Z, moment.X, moment.Y, moment.Z,
            c * vx + s * vy, c * vy - s * vx);
    }
}
