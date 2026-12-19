using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

/// <summary>
/// Flat four node shell. Bending and transverse shear follow MITC4 (Bathe and Dvorkin, 1986). The membrane adds
/// incompatible modes in the form of Taylor, Beresford and Wilson (1976). Drilling is optional. It ties each corner rotation
/// about the normal to the in-plane rotation of the material with the shear modulus (Hughes and Brezzi, 1989), so a rigid
/// motion, a constant strain and pure bending still cost no extra energy.
/// </summary>
public sealed class Quad4Shell
{
    private const int Local = 6;
    private const int Planar = 12;

    private sealed class Membrane(double[,] stiffness, double[,] modes)
    {
        // Corner DOFs u and v, then the four rotations about the normal. Modes gives the four internal amplitudes from them.
        public double[,] Stiffness { get; } = stiffness;
        public double[,] Modes { get; } = modes;
    }

    /// <summary>Stiffness in global axes: 12 by 12 for a membrane, otherwise 24 by 24 with three translations and three rotations per corner.</summary>
    public double[,] Matrix(ShellQuad quad, IReadOnlyList<V3> corners)
    {
        Check(quad);
        var g = new QuadGeometry(corners);
        var k = new double[4 * Local, 4 * Local];
        var membrane = InPlane(quad, g).Stiffness;
        for (int i = 0; i < Planar; i++)
        for (int j = 0; j < Planar; j++) k[Slot(i), Slot(j)] = membrane[i, j];
        if (quad.Bending > 0) Plate(quad, g, k);
        int width = quad.Bending == 0 ? 3 : 6;
        var t = Transform(g, width);
        return Congruence(k, t);
    }

    /// <summary>Forces per length at the centre, in the local axes of the triangle elements.</summary>
    public ShellForces Recover(ShellQuad quad, IReadOnlyList<V3> corners, double[] displacements)
    {
        Check(quad);
        var g = new QuadGeometry(corners);
        int width = quad.Bending == 0 ? 3 : 6;
        if (displacements.Length != 4 * width) throw new InvalidDataException("MS1604 Invalid quad displacement width.");
        var t = Transform(g, width);
        var local = new double[4 * Local];
        for (int i = 0; i < local.Length; i++)
        for (int j = 0; j < displacements.Length; j++) local[i] += t[i, j] * displacements[j];

        var modes = InPlane(quad, g).Modes;
        var motion = new double[Planar + 4];
        for (int i = 0; i < Planar; i++) motion[i] = local[Slot(i)];
        for (int i = 0; i < 4; i++)
        for (int j = 0; j < Planar; j++) motion[Planar + i] += modes[i, j] * motion[j];
        var strain = Times(InPlaneStrain(g, 0, 0), motion);
        double nu = quad.Material.Nu;
        double elastic = quad.Material.E / (1 - nu * nu);
        double axial = elastic * quad.Thickness * quad.MembraneScale;
        (double X, double Y, double Xy) force = (axial * (strain[0] + nu * strain[1]), axial * (strain[1] + nu * strain[0]), axial * (1 - nu) / 2 * strain[2]);
        (double X, double Y, double Xy) moment = default;
        double vx = 0, vy = 0;
        if (quad.Bending > 0)
        {
            double rigidity = Rigidity(quad);
            var curvature = Times(Curvature(g, 0, 0), local);
            moment = (rigidity * (curvature[0] + nu * curvature[1]), rigidity * (curvature[1] + nu * curvature[0]), rigidity * (1 - nu) / 2 * curvature[2]);
            var shear = Times(Shear(g, 0, 0), local);
            vx = ShearStiffness(quad) * shear[0];
            vy = ShearStiffness(quad) * shear[1];
        }
        var up = double.Hypot(g.Normal.X, g.Normal.Y) <= Conventions.PanelOrientationTolerance ? new V3(0, 1, 0) : new V3(0, 0, 1);
        var one = up.Cross(g.Normal).Unit();
        double c = one.Dot(g.Ex);
        double s = one.Dot(g.Ey);
        V3 Turn((double X, double Y, double Xy) v) => new(c * c * v.X + s * s * v.Y + 2 * c * s * v.Xy, s * s * v.X + c * c * v.Y - 2 * c * s * v.Xy,
            c * s * (v.Y - v.X) + (c * c - s * s) * v.Xy);
        var f = Turn(force);
        var m = Turn(moment);
        return new(f.X, f.Y, f.Z, m.X, m.Y, m.Z, c * vx + s * vy, c * vy - s * vx);
    }

    /// <summary>Area that each corner carries of a uniform load or mass.</summary>
    public static double[] Shares(IReadOnlyList<V3> corners) => new QuadGeometry(corners).Shares();

    private static void Check(ShellQuad quad)
    {
        bool valid = double.IsFinite(quad.Material.E) && quad.Material.E > 0 && quad.Material.Nu is > -1 and < 0.5 &&
            double.IsFinite(quad.Thickness) && quad.Thickness > 0 && double.IsFinite(quad.MembraneScale) && quad.MembraneScale > 0 &&
            double.IsFinite(quad.Bending) && quad.Bending >= 0;
        valid &= !quad.Drilling || quad.Bending > 0;
        if (!valid) throw new InvalidDataException("MS1604 Invalid quad material, thickness or modifier.");
    }

    private static double Rigidity(ShellQuad q) =>
        q.Material.E * Math.Pow(q.Thickness, 3) * q.Bending / (12 * (1 - q.Material.Nu * q.Material.Nu));

    private static double ShearStiffness(ShellQuad q) => 5d / 6 * q.Material.E * q.Thickness / (2 * (1 + q.Material.Nu));

    private static int Slot(int i) => i < 8 ? i / 2 * Local + i % 2 : (i - 8) * Local + 5;

    // Rows: strain x, strain y, shear strain, and nodal rotation less material rotation.
    // Columns: u and v of four corners, four rotations about the normal, then u and v of two internal modes.
    private static double[,] InPlaneStrain(QuadGeometry g, double xi, double eta)
    {
        var b = new double[4, Planar + 4];
        var p = g.At(xi, eta);
        void Fill(int column, (double X, double Y) d)
        {
            b[0, column] = d.X;
            b[1, column + 1] = d.Y;
            b[2, column] = d.Y;
            b[2, column + 1] = d.X;
            b[3, column] = d.Y / 2;
            b[3, column + 1] = -d.X / 2;
        }
        for (int i = 0; i < 4; i++)
        {
            Fill(2 * i, p.Gradient(QuadGeometry.Xi[i] * (1 + eta * QuadGeometry.Eta[i]) / 4, QuadGeometry.Eta[i] * (1 + xi * QuadGeometry.Xi[i]) / 4));
            b[3, 8 + i] = p.N[i];
        }
        // Modes 1 - xi^2 and 1 - eta^2 use the tangents at the centre, so a distorted element still passes the patch test.
        var centre = g.At(0, 0);
        double scale = centre.Det / p.Det;
        var first = centre.Gradient(-2 * xi, 0);
        var second = centre.Gradient(0, -2 * eta);
        Fill(Planar, (first.X * scale, first.Y * scale));
        Fill(Planar + 2, (second.X * scale, second.Y * scale));
        return b;
    }

    private static Membrane InPlane(ShellQuad quad, QuadGeometry g)
    {
        double nu = quad.Material.Nu;
        double d = quad.Material.E * quad.Thickness * quad.MembraneScale / (1 - nu * nu);
        double tie = quad.Drilling ? quad.Material.E * quad.Thickness * quad.MembraneScale / (2 * (1 + nu)) : 0;
        var k = new double[Planar + 4, Planar + 4];
        foreach (var (xi, eta) in QuadGeometry.Points())
        {
            var b = InPlaneStrain(g, xi, eta);
            double det = g.At(xi, eta).Det;
            Isotropic(k, b, d * det, nu);
            if (tie == 0) continue;
            for (int i = 0; i < Planar + 4; i++)
            for (int j = 0; j < Planar + 4; j++) k[i, j] += tie * det * b[3, i] * b[3, j];
        }
        var modes = Solve(k);
        var stiffness = new double[Planar, Planar];
        for (int i = 0; i < Planar; i++)
        for (int j = 0; j <= i; j++)
        {
            double sum = k[i, j];
            for (int m = 0; m < 4; m++) sum += k[i, Planar + m] * modes[m, j];
            stiffness[i, j] = stiffness[j, i] = sum;
        }
        return new(stiffness, modes);
    }

    // Internal amplitudes that leave no internal force: -inverse(Kmm) Kmc, by Cholesky.
    private static double[,] Solve(double[,] k)
    {
        var l = new double[4, 4];
        for (int i = 0; i < 4; i++)
        for (int j = 0; j <= i; j++)
        {
            double sum = k[Planar + i, Planar + j];
            for (int m = 0; m < j; m++) sum -= l[i, m] * l[j, m];
            l[i, j] = i == j ? Math.Sqrt(sum) : sum / l[j, j];
        }
        var x = new double[4, Planar];
        for (int column = 0; column < Planar; column++)
        {
            for (int i = 0; i < 4; i++)
            {
                double sum = -k[Planar + i, column];
                for (int m = 0; m < i; m++) sum -= l[i, m] * x[m, column];
                x[i, column] = sum / l[i, i];
            }
            for (int i = 3; i >= 0; i--)
            {
                double sum = x[i, column];
                for (int m = i + 1; m < 4; m++) sum -= l[m, i] * x[m, column];
                x[i, column] = sum / l[i, i];
            }
        }
        return x;
    }

    // Local DOFs of a corner: u, v, w and the rotations about local x, y and the normal. A point at height z moves by z ry along x and -z rx along y.
    private static double[,] Curvature(QuadGeometry g, double xi, double eta)
    {
        var b = new double[3, 4 * Local];
        var p = g.At(xi, eta);
        for (int i = 0; i < 4; i++)
        {
            var (dx, dy) = p.Gradient(QuadGeometry.Xi[i] * (1 + eta * QuadGeometry.Eta[i]) / 4, QuadGeometry.Eta[i] * (1 + xi * QuadGeometry.Xi[i]) / 4);
            b[0, i * Local + 4] = dx;
            b[1, i * Local + 3] = -dy;
            b[2, i * Local + 4] = dy;
            b[2, i * Local + 3] = -dx;
        }
        return b;
    }

    // Shear strains sampled along the edges at their midpoints and interpolated linearly across the element.
    private static double[,] Shear(QuadGeometry g, double xi, double eta)
    {
        var along = new double[2, 4 * Local];
        void Edge(int row, int i, int j, double share)
        {
            double tx = (g.X[j] - g.X[i]) / 2;
            double ty = (g.Y[j] - g.Y[i]) / 2;
            along[row, i * Local + 2] -= share / 2;
            along[row, j * Local + 2] += share / 2;
            foreach (int node in new[] { i, j })
            {
                along[row, node * Local + 4] += share * tx / 2;
                along[row, node * Local + 3] -= share * ty / 2;
            }
        }
        Edge(0, 0, 1, (1 - eta) / 2);
        Edge(0, 3, 2, (1 + eta) / 2);
        Edge(1, 0, 3, (1 - xi) / 2);
        Edge(1, 1, 2, (1 + xi) / 2);
        var b = new double[2, 4 * Local];
        var p = g.At(xi, eta);
        for (int d = 0; d < 4 * Local; d++) (b[0, d], b[1, d]) = p.Gradient(along[0, d], along[1, d]);
        return b;
    }

    private static void Plate(ShellQuad quad, QuadGeometry g, double[,] k)
    {
        double rigidity = Rigidity(quad);
        double shear = ShearStiffness(quad);
        foreach (var (xi, eta) in QuadGeometry.Points())
        {
            double det = g.At(xi, eta).Det;
            Isotropic(k, Curvature(g, xi, eta), rigidity * det, quad.Material.Nu);
            var b = Shear(g, xi, eta);
            for (int i = 0; i < 4 * Local; i++)
            for (int j = 0; j < 4 * Local; j++) k[i, j] += shear * det * (b[0, i] * b[0, j] + b[1, i] * b[1, j]);
        }
    }

    private static void Isotropic(double[,] k, double[,] b, double d, double nu)
    {
        int n = k.GetLength(0);
        for (int i = 0; i < n; i++)
        for (int j = 0; j < n; j++)
        {
            k[i, j] += d * (b[0, i] * b[0, j] + b[1, i] * b[1, j] + nu * (b[0, i] * b[1, j] + b[1, i] * b[0, j]) + (1 - nu) / 2 * b[2, i] * b[2, j]);
        }
    }

    // A warped corner is tied to its flat position by a rigid arm along the normal.
    private static double[,] Transform(QuadGeometry g, int width)
    {
        var t = new double[4 * Local, 4 * width];
        for (int i = 0; i < 4; i++)
        for (int d = 0; d < 3; d++)
        {
            int row = i * Local;
            int column = i * width + d;
            t[row, column] = g.Ex[d];
            t[row + 1, column] = g.Ey[d];
            t[row + 2, column] = g.Normal[d];
            if (width == 3) continue;
            t[row, column + 3] = -g.Z[i] * g.Ey[d];
            t[row + 1, column + 3] = g.Z[i] * g.Ex[d];
            t[row + 3, column + 3] = g.Ex[d];
            t[row + 4, column + 3] = g.Ey[d];
            t[row + 5, column + 3] = g.Normal[d];
        }
        return t;
    }

    private static double[,] Congruence(double[,] k, double[,] t)
    {
        int n = k.GetLength(0);
        int m = t.GetLength(1);
        var half = new double[n, m];
        for (int i = 0; i < n; i++)
        for (int a = 0; a < n; a++)
        {
            if (k[i, a] == 0) continue;
            for (int j = 0; j < m; j++) half[i, j] += k[i, a] * t[a, j];
        }
        var result = new double[m, m];
        for (int i = 0; i < m; i++)
        for (int j = 0; j <= i; j++)
        {
            double sum = 0;
            for (int a = 0; a < n; a++) sum += t[a, i] * half[a, j];
            result[i, j] = result[j, i] = sum;
        }
        return result;
    }

    private static double[] Times(double[,] a, double[] x)
    {
        var y = new double[a.GetLength(0)];
        for (int i = 0; i < y.Length; i++)
        for (int j = 0; j < x.Length; j++) y[i] += a[i, j] * x[j];
        return y;
    }
}
