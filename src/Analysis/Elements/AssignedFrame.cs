using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

public static class AssignedFrame
{
    private const int NodeSize = 6;
    private const int Size = 2 * NodeSize;

    public static V3 Arm(Frame f, bool atJ)
    {
        var settings = f.Assignments ?? new();
        int grid = settings.CardinalPoint <= 9 ? settings.CardinalPoint - 1 : 4;
        return new(atJ ? -settings.Offsets.J : settings.Offsets.I,
            (1 - grid / 3) * f.Depth / 2, (1 - grid % 3) * f.Width / 2);
    }

    /// <summary>Local movement of the ends of the flexible part from the global movement of the nodes.</summary>
    internal static double[,] EndMotion(Frame f, V3[] axes)
    {
        var map = new double[Size, Size];
        for (int node = 0; node < 2; node++)
        {
            int start = node * NodeSize;
            var arm = Arm(f, node == 1);
            for (int d = 0; d < 3; d++)
            {
                var spin = new V3(axes[0][d], axes[1][d], axes[2][d]).Cross(arm);
                for (int row = 0; row < 3; row++)
                {
                    map[start + row, start + d] = axes[row][d];
                    map[start + row + 3, start + d + 3] = axes[row][d];
                    map[start + row, start + d + 3] = spin[row];
                }
            }
        }
        return map;
    }

    public static double[,] Matrix(V3 span, Frame f)
    {
        var settings = f.Assignments ?? new();
        var factors = f.Factors ?? new();
        double length = span.Length();
        if (settings.Error(length, f.UsesGeneralSection) is string error)
        {
            throw new InvalidDataException($"{error} Frame {f.Id}.");
        }
        if (f.Assignments != null && factors.ReleaseI)
        {
            throw new InvalidDataException("MS1502 Conflicting frame release formats.");
        }
        if (settings.Releases == default && settings.Offsets == default && settings.CardinalPoint == 10)
        {
            return Elements.Beam(span, f.Material, f.Width, f.Depth, f.Factors);
        }
        Elements.ValidateFrame(f.Material, f.Width, f.Depth, factors);
        var axes = Elements.Axes(span, factors.Angle);
        var map = EndMotion(f, axes);
        var k = new double[Size, Size];
        void Energy(double stiffness, double[] vector)
        {
            if (!double.IsFinite(stiffness) || stiffness <= 0)
            {
                throw new InvalidDataException("MS1502 Unrepresentable frame stiffness.");
            }
            for (int i = 0; i < Size; i++)
            for (int j = 0; j <= i; j++)
            {
                k[j, i] = k[i, j] += stiffness * vector[i] * vector[j];
            }
        }
        static double Compliance(double? spring) => spring is double s ? 1 / s : 0;
        void Series(int dof, double rigidity, double? left, double? right)
        {
            if (left == 0 || right == 0) return;
            var extension = new double[Size];
            for (int d = 0; d < Size; d++)
            {
                extension[d] = map[NodeSize + dof, d] - map[dof, d];
            }
            Energy(1 / (length / rigidity + Compliance(left) + Compliance(right)), extension);
        }

        var iEnd = settings.Releases.I;
        var jEnd = settings.Releases.J;
        double area = f.Width * f.Depth;
        double ea = f.Material.E * area;
        double g = f.Material.E / (2 * (1 + f.Material.Nu));
        Series(0, ea * factors.Axial, iEnd.P, jEnd.P);
        Series(3, g * Elements.Torsion(f.Width, f.Depth) * factors.Torsion, iEnd.T, jEnd.T);

        var offsets = settings.Offsets;
        double clear = length - offsets.I - offsets.J;
        double flexible = length - offsets.RigidZoneFactor * (offsets.I + offsets.J);
        double center = (flexible / 2 - (1 - offsets.RigidZoneFactor) * offsets.I) / clear;
        void Bend(int displacement, int rotation, int sign, double ei, double ga,
            double? vi, double? vj, double? mi, double? mj)
        {
            if (mi == 0 && mj == 0) return;
            var left = new double[Size];
            var right = new double[Size];
            for (int d = 0; d < Size; d++)
            {
                double chord = sign * (map[NodeSize + displacement, d] - map[displacement, d]) / clear;
                left[d] = map[rotation, d] - chord;
                right[d] = map[NodeSize + rotation, d] - chord;
            }
            if (vi == 0 || vj == 0)
            {
                if (mi == 0 || mj == 0) return;
                for (int d = 0; d < Size; d++)
                {
                    left[d] -= right[d];
                }
                Energy(1 / (flexible / ei + Compliance(mi) + Compliance(mj)), left);
                return;
            }
            // Integrate the linear moment exactly via its mean and variance.
            double bend = flexible / ei;
            double common = (flexible / ga + Compliance(vi) + Compliance(vj)
                + bend * flexible * flexible / 12) / (clear * clear);
            double a = common + bend * (1 - center) * (1 - center);
            double b = common - bend * center * (1 - center);
            double c = common + bend * center * center;
            if (mi == 0)
            {
                Energy(1 / (c + Compliance(mj)), right);
                return;
            }
            if (mj == 0)
            {
                Energy(1 / (a + Compliance(mi)), left);
                return;
            }
            double determinant = common * bend + a * Compliance(mj) + c * Compliance(mi)
                + Compliance(mi) * Compliance(mj);
            a += Compliance(mi);
            Energy(1 / a, left);
            for (int d = 0; d < Size; d++)
            {
                right[d] -= b / a * left[d];
            }
            Energy(a / determinant, right);
        }
        double shear = g * area * (5d / 6);
        Bend(1, 5, 1, ea * f.Depth * f.Depth * factors.Iz / 12, shear * factors.ShearY,
            iEnd.V2, jEnd.V2, iEnd.M3, jEnd.M3);
        Bend(2, 4, -1, ea * f.Width * f.Width * factors.Iy / 12, shear * factors.ShearZ,
            iEnd.V3, jEnd.V3, iEnd.M2, jEnd.M2);
        return k;
    }
}
