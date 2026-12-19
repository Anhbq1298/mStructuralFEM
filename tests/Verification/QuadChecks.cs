using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

/// <summary>
/// Quad4Shell against exact states and published solutions. Reference values for the beam, twisted beam, roof and hemisphere
/// problems are those of MacNeal and Harder, "A proposed standard set of problems to test finite element accuracy", 1985.
/// </summary>
public sealed class QuadChecks
{
    private static readonly V3[] Skewed = [new(0.1, -0.2, 0), new(2.3, 0.3, 0), new(1.9, 1.8, 0), new(-0.3, 1.2, 0)];

    private static ShellQuad Property(double e, double nu, double t, double bending = 1, bool drilling = false) =>
        new("q", 0, 1, 2, 3, new(e, nu, 0), t, 1, bending, "", drilling);

    private static double[] Times(double[,] k, double[] u) =>
        [.. Enumerable.Range(0, u.Length).Select(i => Enumerable.Range(0, u.Length).Sum(j => k[i, j] * u[j]))];

    // Turns a point by 40, 25 and 70 degrees about x, y and z.
    private static V3 Turn(V3 p)
    {
        foreach (var (axis, degrees) in new[] { (0, 40d), (1, 25d), (2, 70d) })
        {
            var (s, c) = Math.SinCos(degrees * Math.PI / 180);
            p = axis switch
            {
                0 => new(p.X, c * p.Y - s * p.Z, s * p.Y + c * p.Z),
                1 => new(c * p.X + s * p.Z, p.Y, c * p.Z - s * p.X),
                _ => new(c * p.X - s * p.Y, s * p.X + c * p.Y, p.Z)
            };
        }
        return p;
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(0.15, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(0.15, 1, false)]
    [InlineData(0, 1, true)]
    [InlineData(0.15, 1, true)]
    public void RigidMotionMakesNoForceAndTheMatrixIsSymmetric(double warp, double bending, bool drilling)
    {
        var corners = Skewed.Select((p, i) => Turn(p with { Z = i % 2 == 0 ? warp : -warp })).ToArray();
        var k = new Quad4Shell().Matrix(Property(3e10, 0.2, 0.2, bending, drilling), corners);
        int width = bending == 0 ? 3 : 6;
        double scale = Enumerable.Range(0, 4 * width).Max(i => k[i, i]);
        for (int mode = 0; mode < 6; mode++)
        {
            // A warped membrane has no rotations, so only translations are exact.
            if (bending == 0 && warp > 0 && mode > 2) continue;
            var axis = new V3(mode % 3 == 0 ? 1 : 0, mode % 3 == 1 ? 1 : 0, mode % 3 == 2 ? 1 : 0);
            var u = corners.SelectMany(p =>
            {
                var move = mode < 3 ? axis : axis.Cross(p);
                var turn = mode < 3 ? default : axis;
                double[] all = [move.X, move.Y, move.Z, turn.X, turn.Y, turn.Z];
                return all.Take(width);
            }).ToArray();
            Assert.All(Times(k, u), f => Assert.InRange(Math.Abs(f), 0, 1e-12 * scale));
        }
        for (int i = 0; i < 4 * width; i++)
        for (int j = 0; j < i; j++) Assert.Equal(k[i, j], k[j, i]);
    }

    // One inner corner is moved so that no element of the patch is a rectangle.
    private static ShellModel Patch(double bending) => new(
        [new(0, 0, 0), new(0.24, 0, 0), new(0.24, 0.12, 0), new(0, 0.12, 0), new(0.04, 0.02, 0), new(0.18, 0.03, 0), new(0.16, 0.08, 0), new(0.08, 0.08, 0)],
        [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 6, 7]], Property(1e6, 0.25, 0.001, bending));

    [Fact]
    public void PatchOfSkewedQuadsHoldsConstantStrainExactly()
    {
        var model = Patch(0);
        var element = new Quad4Shell();
        static (double, double) Exact(V3 p) => (1e-3 * (p.X + p.Y / 2), 1e-3 * (p.Y + p.X / 2));
        // Inner nodes at the exact field must be in balance.
        var force = new double[24];
        foreach (var quad in new int[][] { [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 6, 7] })
        {
            var corners = model.Corners(quad);
            var u = corners.SelectMany(p => new[] { Exact(p).Item1, Exact(p).Item2, 0 }).ToArray();
            var f = Times(element.Matrix(Property(1e6, 0.25, 0.001, 0), corners), u);
            for (int i = 0; i < 12; i++) force[3 * quad[i / 3] + i % 3] += f[i];
            var found = element.Recover(Property(1e6, 0.25, 0.001, 0), corners, u);
            // Stress 1333 and shear 400 times the thickness 0.001.
            Assert.Equal(1e6 * 1e-3 / (1 - 0.25) * 0.001, found.F11, 1e-9);
            Assert.Equal(1e6 * 1e-3 / (1 - 0.25) * 0.001, found.F22, 1e-9);
            Assert.Equal(400 * 0.001, Math.Abs(found.F12), 1e-9);
        }
        Assert.All(force[12..], f => Assert.InRange(Math.Abs(f), 0, 1e-12));
    }

    [Fact]
    public void PatchOfSkewedQuadsHoldsConstantCurvatureExactly()
    {
        var model = Patch(1);
        var property = Property(1e6, 0.25, 0.001);
        var element = new Quad4Shell();
        // w = (x^2 + x y + y^2) / 2000. Rotation about x is dw/dy and about y is -dw/dx.
        static double[] Exact(V3 p) => [0, 0, 1e-3 * (p.X * p.X + p.X * p.Y + p.Y * p.Y) / 2, 1e-3 * (p.Y + p.X / 2), -1e-3 * (p.X + p.Y / 2), 0];
        var force = new double[48];
        foreach (var quad in new int[][] { [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 6, 7] })
        {
            var corners = model.Corners(quad);
            var u = corners.SelectMany(Exact).ToArray();
            var f = Times(element.Matrix(property, corners), u);
            for (int i = 0; i < 24; i++) force[6 * quad[i / 6] + i % 6] += f[i];
            var found = element.Recover(property, corners, u);
            // Surface stress 0.667 and twisting stress 0.2, times t^2 / 6.
            Assert.Equal(1e6 * 1e-9 * 1e-3 / (12 * 0.75), Math.Abs(found.M11), 1e-12);
            Assert.Equal(Math.Abs(found.M11), Math.Abs(found.M22), 1e-12);
            Assert.Equal(0.2 * 1e-6 / 6, Math.Abs(found.M12), 1e-12);
            Assert.InRange(Math.Abs(found.V13) + Math.Abs(found.V23), 0, 1e-9);
        }
        Assert.All(force[24..], f => Assert.InRange(Math.Abs(f), 0, 1e-12));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    [InlineData(-45)]
    public void SlenderCantileverMatchesMacNealAndHarder(double tilt)
    {
        // Length 6, depth 0.2, thickness 0.1, six elements. Tilt 45 gives parallelograms.
        double lean = Math.Tan(tilt * Math.PI / 180) * 0.2;
        ShellModel Beam()
        {
            var model = ShellModel.Grid(6, 1, (x, y) => new(6 * x + (x is > 0 and < 1 ? lean * (y - 0.5) : 0), 0.2 * y, 0), Property(1e7, 0.3, 0.1));
            return model.Hold(p => p.X < 1e-9, 0, 1, 2, 3, 4, 5);
        }
        double Tip(int direction, V3 force)
        {
            var model = Beam();
            foreach (double y in new[] { 0, 0.2 })
            {
                int node = model.Node(new(6, y, 0));
                for (int d = 0; d < 3; d++) model.Loads[6 * node + d] += force[d] / 2;
            }
            var u = model.Solve();
            return (u[6 * model.Node(new(6, 0, 0)) + direction] + u[6 * model.Node(new(6, 0.2, 0)) + direction]) / 2;
        }
        Assert.InRange(Tip(0, new(1, 0, 0)) / 3e-5, 0.985, 1.005);
        Assert.InRange(Tip(2, new(0, 0, 1)) / 0.4321, 0.95, 1.02);
        double inPlane = Tip(1, new(0, 1, 0)) / 0.1081;
        // Skewed elements of aspect ratio 5 stay flexible enough. Rectangles are nearly exact.
        Assert.InRange(inPlane, tilt == 0 ? 0.985 : 0.6, 1.02);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WallInPureBendingIsExactWithOneElementAcrossTheDepth(bool drilling)
    {
        // Length 10, depth 2, thickness 0.1. Moment by a couple at the end. Constant strain triangles lock here.
        double e = 1e7, depth = 2, t = 0.1, length = 10, moment = 1000;
        var model = ShellModel.Grid(5, 1, (x, y) => new(length * x, depth * y, 0), Property(e, 0, t, drilling ? 1 : 0, drilling));
        model.Hold(p => p.X < 1e-9, 0, 1, 5).Hold(_ => true, 2, 3, 4);
        model.Loads[6 * model.Node(new(length, 0, 0))] = moment / depth;
        model.Loads[6 * model.Node(new(length, depth, 0))] = -moment / depth;
        double found = model.Solve()[6 * model.Node(new(length, 0, 0)) + 1];
        double exact = moment * length * length / (2 * e * t * Math.Pow(depth, 3) / 12);
        Assert.InRange(Math.Abs(found / exact - 1), 0, 1e-9);
    }

    [Fact]
    public void CurvedBeamMatchesMacNealAndHarder()
    {
        // Quarter ring, inner radius 4.12, outer 4.32, thickness 0.1, six elements.
        ShellModel Ring() => ShellModel.Grid(6, 1, (x, y) =>
        {
            var (s, c) = Math.SinCos(x * Math.PI / 2);
            return new((4.12 + 0.2 * y) * s, (4.12 + 0.2 * y) * c, 0);
        }, Property(1e7, 0.25, 0.1)).Hold(p => p.X < 1e-9, 0, 1, 2, 3, 4, 5);
        double Tip(int direction)
        {
            var model = Ring();
            foreach (double r in new[] { 4.12, 4.32 }) model.Loads[6 * model.Node(new(r, 0, 0)) + direction] = 0.5;
            return model.Solve()[6 * model.Node(new(4.12, 0, 0)) + direction];
        }
        // Thin ring check of the reference for a radial tip force: pi P R^3 / (4 E I) = 0.0885.
        Assert.InRange(Tip(0) / 0.08734, 0.85, 1.03);
        Assert.InRange(Tip(2) / 0.5022, 0.85, 1.03);
    }

    [Theory]
    [InlineData(0.32, 0.005424, 0.001754, 1)]
    [InlineData(0.0032, 0.005256, 0.001294, 1e-6)]
    public void TwistedBeamHandlesWarpedElements(double thickness, double inPlane, double outOfPlane, double force)
    {
        // Length 12, width 1.1, turned by 90 degrees from root to tip.
        double Tip(int direction)
        {
            var model = ShellModel.Grid(24, 4, (x, y) =>
            {
                var (s, c) = Math.SinCos(x * Math.PI / 2);
                return new(12 * x, (y - 0.5) * 1.1 * c, (y - 0.5) * 1.1 * s);
            }, Property(29e6, 0.22, thickness, 1, true)).Hold(p => p.X < 1e-9, 0, 1, 2, 3, 4, 5);
            for (int j = 0; j <= 4; j++)
            {
                double share = j is 0 or 4 ? 0.125 : 0.25;
                model.Loads[6 * model.Node(new(12, 0, (j / 4d - 0.5) * 1.1)) + direction] = share * force;
            }
            return model.Solve()[6 * model.Node(new(12, 0, 0)) + direction];
        }
        Assert.InRange(Tip(2) / inPlane, 0.97, 1.03);
        Assert.InRange(Tip(1) / outOfPlane, 0.97, 1.03);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScordelisLoRoofConvergesToTheReference(bool drilling)
    {
        // Radius 25, length 50, half angle 40 degrees, weight 90 per area. One quarter with symmetry.
        double Edge(int n)
        {
            var model = ShellModel.Grid(n, n, (x, y) =>
            {
                var (s, c) = Math.SinCos(40 * Math.PI / 180 * x);
                return new(25 * s, 25 * y, 25 * c);
            }, Property(4.32e8, 0, 0.25, 1, drilling));
            model.Hold(p => p.Y < 1e-9, 0, 2).Hold(p => p.Y > 25 - 1e-9, 1, 3, 5).Hold(p => p.X < 1e-9, 0, 4, 5);
            model.Press(new(0, 0, -90));
            return -model.Solve()[6 * model.Node(new(25 * Math.Sin(40 * Math.PI / 180), 25, 25 * Math.Cos(40 * Math.PI / 180))) + 2];
        }
        double[] found = [Edge(4), Edge(8), Edge(16)];
        Assert.InRange(found[2] / 0.3024, 0.98, 1.02);
        Assert.True(Math.Abs(found[2] - 0.3024) < Math.Abs(found[0] - 0.3024) && Math.Abs(found[2] - found[1]) < Math.Abs(found[1] - found[0]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PinchedHemisphereMatchesTheReference(bool drilling)
    {
        // Radius 10, thickness 0.04, 18 degree hole, unit forces on one quarter.
        var model = ShellModel.Grid(16, 16, (x, y) =>
        {
            var (s, c) = Math.SinCos(x * Math.PI / 2);
            var (up, flat) = Math.SinCos(y * 72 * Math.PI / 180);
            return new(10 * flat * c, 10 * flat * s, 10 * up);
        }, Property(6.825e7, 0.3, 0.04, 1, drilling));
        model.Hold(p => p.Y < 1e-9, 1, 3, 5).Hold(p => p.X < 1e-9, 0, 4, 5);
        int a = model.Node(new(10, 0, 0));
        int b = model.Node(new(0, 10, 0));
        model.Hold(p => (p - new V3(10, 0, 0)).Length() < 1e-9, 2);
        model.Loads[6 * a] = 1;
        model.Loads[6 * b + 1] = -1;
        double found = model.Solve()[6 * a];
        Assert.InRange(found / 0.094, 0.95, 1.02);
    }

    [Theory]
    [InlineData(false, 0.00406235, 0.01)]
    [InlineData(true, 0.00126532, 0.01)]
    public void SquarePlateConvergesToTheSeriesSolution(bool clamped, double coefficient, double allowed)
    {
        // Side 4, thickness 0.02, uniform load. Quarter model with symmetry. Coefficients are w D / (q L^4).
        double e = 3e10, nu = 0.3, t = 0.02, q = 100, side = 4;
        double Centre(int n)
        {
            var model = ShellModel.Grid(n, n, (x, y) => new(side / 2 * x, side / 2 * y, 0), Property(e, nu, t));
            model.Hold(_ => true, 0, 1);
            int[] atX = clamped ? [2, 3, 4] : [2, 3];
            int[] atY = clamped ? [2, 3, 4] : [2, 4];
            model.Hold(p => p.X < 1e-9, atX).Hold(p => p.Y < 1e-9, atY).Hold(p => p.X > side / 2 - 1e-9, 4).Hold(p => p.Y > side / 2 - 1e-9, 3);
            model.Press(new(0, 0, -q));
            double d = e * t * t * t / (12 * (1 - nu * nu));
            return -model.Solve()[6 * model.Node(new(side / 2, side / 2, 0)) + 2] * d / (q * Math.Pow(side, 4));
        }
        Assert.InRange(Math.Abs(Centre(8) / coefficient - 1), 0, allowed);
        Assert.True(Math.Abs(Centre(8) - coefficient) < Math.Abs(Centre(4) - coefficient));
    }

    [Fact]
    public void SharesOfAUniformLoadKeepTheForceAndItsMoment()
    {
        var shares = Quad4Shell.Shares(Skewed);
        // Shoelace area and first moment of the polygon.
        double area = 0, mx = 0, my = 0;
        for (int i = 0; i < 4; i++)
        {
            var p = Skewed[i];
            var r = Skewed[(i + 1) % 4];
            double cross = p.X * r.Y - r.X * p.Y;
            area += cross / 2;
            mx += (p.X + r.X) * cross / 6;
            my += (p.Y + r.Y) * cross / 6;
        }
        Assert.Equal(area, shares.Sum(), 1e-12);
        Assert.Equal(mx, shares.Zip(Skewed, (s, p) => s * p.X).Sum(), 1e-12);
        Assert.Equal(my, shares.Zip(Skewed, (s, p) => s * p.Y).Sum(), 1e-12);
    }

    [Fact]
    public void InvertedQuadIsRejected() =>
        Assert.Throws<InvalidDataException>(() => new Quad4Shell().Matrix(Property(1, 0, 1), [new(0, 0, 0), new(1, 0, 0), new(0.1, 0.1, 0), new(0, 1, 0)]));
}
