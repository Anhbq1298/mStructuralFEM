using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Application.Interop;
using Structural.Application.Queries;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Structural.Design.DesignCodes;
using Xunit;
public class BuildingChecks
{
    static readonly Elastic Concrete = new(30e9, .2, 24000);
    static double[] Multiply(double[,] k, double[] v) => Enumerable.Range(0, v.Length).Select(i => v.Select((x, j) => x * k[i, j]).Sum()).ToArray();
    [Fact]
    public void CantileverBendingAndTwist()
    {
        double l = 3, b = .2, h = .3, g = 12.5e9;
        var k = Elements.Beam(new(l, 0, 0), Concrete, b, h);
        var reduced = new Sparse(6);
        for (int i = 0; i < 6; i++) for (int j = i; j < 6; j++) reduced.Add(i, j, k[i + 6, j + 6]);
        var u = reduced.Factorize().Solve([1000, 0, 2000, 500, 0, 0]);
        double ei = 30e9 * b * h * h * h / 12;
        Assert.Equal(1000 * l / (30e9 * b * h), u[0], 13);
        Assert.Equal(2000 * (Math.Pow(l, 3) / (3 * ei) + l / (g * 5 / 6 * b * h)), u[2], 12);
        Assert.Equal(-2000 * l * l / (2 * ei), u[4], 12);
        double torsion = h * Math.Pow(b, 3) * (1d / 3 - .21 * b / h * (1 - Math.Pow(b / h, 4) / 12));
        Assert.Equal(500 * l / (g * torsion), u[3], 12);
        var reactions = Multiply(k, [0, 0, 0, 0, 0, 0, .. u]);
        Assert.Equal(-2000, reactions[2], 7); Assert.Equal(6000, reactions[4], 7);
    }
    [Fact]
    public void RigidSpin()
    {
        var k = Elements.Beam(new(1, 2, 3), Concrete, .2, .3);
        Assert.All(Multiply(k, [2, 3, 4, 0, 0, 1, 0, 4, 4, 0, 0, 1]), x => Assert.InRange(Math.Abs(x), 0, 2e-6));
        for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) Assert.InRange(Math.Abs(k[i, j] - k[j, i]), 0, 1e-6);
    }
    [Fact]
    public void MembranePatch()
    {
        var k = Elements.Membrane(new(2, 0, 0), new(0, 1, 0), Concrete, .1);
        var f = Multiply(k, [0, 0, 0, .002, 0, 0, 0, -.0002, 0]);
        Assert.Equal(1.5e6, f[3], 6); Assert.Equal(-1.5e6, f[0], 6); Assert.Equal(0, f[7], 6);
        Assert.All(Multiply(k, [1, 1, 1, 1, 3, 1, 0, 1, 1]), x => Assert.InRange(Math.Abs(x), 0, 1e-6));
    }
    [Fact]
    public void RepeatedSubspace()
    {
        var a = new Sparse(4); a.Add(0, 0, 4); a.Add(1, 1, 8); a.Add(2, 2, 20); a.Add(3, 3, 1);
        var modes = Eigen.Lowest(a.Factorize(), [1, 2, 1, 0], 3);
        Assert.Equal(4, modes[0].Lambda, 10); Assert.Equal(4, modes[1].Lambda, 10); Assert.Equal(20, modes[2].Lambda, 10);
        double[] root = [1, Math.Sqrt(2), 1, 0];
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++)
            Assert.Equal(i == j && i < 2 ? 1d : 0d, modes.Take(2).Sum(m => m.Vector[i] * root[i] * m.Vector[j] * root[j]), 9);
    }
    [Fact]
    public void StoryDriftAndAxialStress()
    {
        var model = new Building([new("A", "Base", new(0, 0, 0), 63), new("A", "Top", new(0, 0, 2), 58)], [new("C", 0, 1, Concrete, .2, .3)], []);
        var solver = new BuildingAnalysis();
        var linear = solver.Solve(model, 1, stability: true); Assert.Equal(Math.Pow(2 * Math.PI / linear.Modes[0].Period, 2) * 2 / 9.80665, linear.Stability!.GravityFactor, 6); var pd = solver.Solve(model, 1, storyPDelta: true);
        Assert.Equal(9.80665 / 2, Math.Pow(2 * Math.PI / linear.Modes[0].Period, 2) - Math.Pow(2 * Math.PI / pd.Modes[0].Period, 2), 7);
        Assert.Equal(2880, linear.Base[2], 7);
        Assert.All(ElasticScreen.Check(new(model, linear, false), 48000), x => Assert.Equal(.5, x.Ratio, 9));
        var unstable = model with { Frames = [new("C", 0, 1, Concrete with { E = 10 }, .2, .3)] };
        Assert.Throws<ArithmeticException>(() => solver.Solve(unstable, 1, storyPDelta: true));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FullMassBasis(bool pd)
    {
        var result = new BuildingStudy(new BuildingAnalysis()).Read(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k"), pd, 24).Result;
        for (int d = 0; d < 3; d++) Assert.Equal(100, result.Modes.Sum(m => m.Participation[d]), 7);
        for (int i = 0; i < 24; i++) for (int j = 0; j <= i; j++)
        {
            var a = result.Modes[i].Shape; var b = result.Modes[j].Shape;
            double product = result.MassKg.Select((m, k) => m * (a[6 * k] * b[6 * k] + a[6 * k + 1] * b[6 * k + 1])).Sum();
            Assert.Equal(i == j ? 1 : 0, product, 8);
        }
    }
    [Fact]
    public void StrictProfile()
    {
        Assert.Contains("Line 2", Assert.Throws<InvalidDataException>(() => BuildingText.Parse(["  UNITS N MM", "  DIAPHRAGM D RIGID"])).Message);
        Assert.Throws<InvalidDataException>(() => BuildingText.Parse(["  UNITS KN M"]));
    }
}
