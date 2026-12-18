using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

// Three edge tangential tying strains, six DOFs at each corner.
public sealed class Mitc3 : ISurfaceFormulation
{
    private const int Size = 18;

    private sealed class Plate
    {
        public readonly double[] X = new double[Size];
        public readonly double[] Y = new double[Size];
        public readonly double[] Twist = new double[Size];
        public readonly double[,] Ties = new double[3, Size];
        public readonly double[] Gx;
        public readonly double[] Gy;
        public readonly double Area, D, Shear, Nu, C, S;

        public Plate(WallTriangle panel, V3 a, V3 b)
        {
            var x = a.Unit();
            var normal = a.Cross(b).Unit();
            var y = normal.Cross(x);
            double length = a.Length();
            double h = b.Dot(y);
            double ratio = b.Dot(x) / length;
            Gx = [-1 / length, 1 / length, 0];
            Gy = [(ratio - 1) / h, -ratio / h, 1 / h];
            Area = length * h / 2;
            Nu = panel.Material.Nu;
            double t = panel.Thickness;
            D = panel.Material.E * t * t * t * panel.Bending / (12 * (1 - Nu * Nu));
            Shear = 5d / 6 * panel.Material.E * t / (2 * (1 + Nu));
            if (!(D > 0 && Shear > 0 && double.IsFinite(D + Shear)))
            {
                throw new InvalidDataException("MS1602 Invalid MITC3 stiffness.");
            }
            var up = double.Hypot(normal.X, normal.Y) <= Conventions.PanelOrientationTolerance
                ? new V3(0, 1, 0) : new V3(0, 0, 1);
            var one = up.Cross(normal).Unit();
            C = one.Dot(x);
            S = one.Dot(y);
            V3[] pos = [default, a, b];
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                var edge = pos[j] - pos[i];
                for (int d = 0; d < 3; d++)
                {
                    int left = 6 * i + d;
                    int right = 6 * j + d;
                    X[left + 3] = -Gx[i] * y[d];
                    Y[left + 3] = Gy[i] * x[d];
                    Twist[left + 3] = Gx[i] * x[d] - Gy[i] * y[d];
                    Ties[i, left] = -normal[d];
                    Ties[i, right] = normal[d];
                    double slope = (edge.Dot(x) * y[d] - edge.Dot(y) * x[d]) / 2;
                    Ties[i, left + 3] = slope;
                    Ties[i, right + 3] = slope;
                }
            }
        }

        public double[] Interpolate(double[] gradient, int point)
        {
            double N(int i) => point < 0 ? 1d / 3 : i == point ? 2d / 3 : 1d / 6;
            var row = new double[Size];
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                double shape = N(i) * gradient[j] - N(j) * gradient[i];
                for (int d = 0; d < Size; d++) row[d] += shape * Ties[i, d];
            }
            return row;
        }
    }

    public double[,] Matrix(WallTriangle element, V3 firstEdge, V3 secondEdge = default)
    {
        var k = new double[Size, Size];
        var membrane = Elements.Membrane(firstEdge, secondEdge, element.Material, element.Thickness * element.MembraneScale);
        var p = new Plate(element, firstEdge, secondEdge);
        for (int i = 0; i < Size; i++)
        for (int j = 0; j <= i; j++)
        {
            double bending = p.X[i] * p.X[j] + p.Y[i] * p.Y[j] +
                p.Nu * (p.X[i] * p.Y[j] + p.Y[i] * p.X[j]) + (1 - p.Nu) * p.Twist[i] * p.Twist[j] / 2;
            double inPlane = i % 6 < 3 && j % 6 < 3 ? membrane[i / 6 * 3 + i % 6, j / 6 * 3 + j % 6] : 0;
            k[j, i] = k[i, j] = inPlane + p.Area * p.D * bending;
        }
        for (int q = 0; q < 3; q++)
        {
            var sx = p.Interpolate(p.Gx, q);
            var sy = p.Interpolate(p.Gy, q);
            for (int i = 0; i < Size; i++)
            for (int j = 0; j <= i; j++)
            {
                k[j, i] = k[i, j] += p.Area * p.Shear / 3 * (sx[i] * sx[j] + sy[i] * sy[j]);
            }
        }
        return k;
    }

    public ShellForces Recover(WallTriangle panel, V3 a, V3 b, double[] displacements)
    {
        if (displacements.Length != Size) throw new InvalidDataException("Invalid MITC3 displacement width.");
        var p = new Plate(panel, a, b);
        var translations = new double[9];
        for (int i = 0; i < 3; i++) Array.Copy(displacements, 6 * i, translations, 3 * i, 3);
        var membrane = ThinShell.Recover(a, b, panel with { Bending = 0 }, translations);
        double Dot(double[] row) => row.Select((value, i) => value * displacements[i]).Sum();
        double mx = -p.D * (Dot(p.X) + p.Nu * Dot(p.Y));
        double my = -p.D * (Dot(p.Y) + p.Nu * Dot(p.X));
        double mxy = -p.D * (1 - p.Nu) * Dot(p.Twist) / 2;
        double vx = p.Shear * Dot(p.Interpolate(p.Gx, -1));
        double vy = p.Shear * Dot(p.Interpolate(p.Gy, -1));
        double c = p.C, s = p.S;
        return membrane with
        {
            M11 = c * c * mx + s * s * my + 2 * c * s * mxy,
            M22 = s * s * mx + c * c * my - 2 * c * s * mxy,
            M12 = c * s * (my - mx) + (c * c - s * s) * mxy,
            V13 = c * vx + s * vy,
            V23 = c * vy - s * vx
        };
    }
}
