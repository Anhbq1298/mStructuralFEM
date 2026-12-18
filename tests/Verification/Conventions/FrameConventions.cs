using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Xunit;
using Xunit.Abstractions;

namespace Verification.Conventions;

public class FrameConventions(ITestOutputHelper output)
{
    private static readonly V3 East = new(1, 0, 0);
    private static readonly V3 North = new(0, 1, 0);
    private static readonly V3 Up = new(0, 0, 1);
    private static readonly Elastic Material = new(30e9, 0.2, 20_000);
    private const int Fixed = 0b111111;
    private const int OnlyRyFree = 0b101111;
    private const int Fz = 2;
    private const int My = 4;
    private const int V2I = 1;
    private const int M3I = 5;
    private const int V2J = 7;
    private const int M3J = 11;
    private const double AxisTolerance = 1e-12;

    private static Frame Segment(string id, int start, int end) =>
        new(id, start, end, Material, 0.2, 0.25);

    private void CheckAxes(V3 span, V3 first, V3 second, V3 third)
    {
        var axes = Elements.Axes(span);
        foreach (var (actual, expected) in axes.Zip(new[] { first, second, third }))
        {
            double error = (actual - expected).Length();
            output.WriteLine($"Axis {actual}, norm error {error:R}");
            Assert.InRange(error, 0, AxisTolerance);
        }
        Assert.Equal(3, axes.Length);
    }

    [Fact]
    public void ColumnDefaultAxes() => CheckAxes(Up * 3, Up, East, North);

    [Fact]
    public void BeamAlongXDefaultAxes() => CheckAxes(East * 4, East, Up, North * -1);

    [Theory]
    [InlineData(0.001)]
    [InlineData(0.002)]
    public void NearVerticalBraceUsesBeamRule(double sine)
    {
        double cosine = Math.Sqrt(1 - sine * sine);
        var span = new V3(sine, 0, cosine);
        CheckAxes(span, span, new(-cosine, 0, sine), North * -1);
        Assert.Equal(MemberRole.Brace, Role(span));
    }

    [Fact]
    public void InsideVerticalToleranceUsesColumnRule()
    {
        const double sine = 0.0005;
        double cosine = Math.Sqrt(1 - sine * sine);
        var span = new V3(sine, 0, cosine);
        CheckAxes(span, span, new(cosine, 0, -sine), North);
        Assert.Equal(MemberRole.Column, Role(span));
    }

    private static MemberRole Role(V3 span)
    {
        var model = new Building([new("I", "Base", default), new("J", "Roof", span)],
            [Segment("F", 0, 1)], []);
        return Assert.Single(MemberCatalog.Classify(model)).Role;
    }

    private void CheckAction(double expected, double actual)
    {
        const double absolute = 1e-8;
        const double relative = 1e-10;
        output.WriteLine($"Expected {expected:R}, actual {actual:R}, absolute error {Math.Abs(actual - expected):R}");
        Assert.InRange(Math.Abs(actual - expected), 0, absolute + relative * Math.Abs(expected));
    }

    [Fact]
    public void SimpleBeamGravityGivesPositiveM3()
    {
        // Each 2 m segment weighs 2 kN. Only the 2 kN midspan lump bends the span.
        var model = new Building(
            [new("A", "L", default, OnlyRyFree), new("B", "L", East * 2),
             new("C", "L", East * 4, OnlyRyFree)],
            [Segment("AB", 0, 1), Segment("BC", 1, 2)], []);
        var result = new BuildingAnalysis().Solve(model, modes: 0);
        var left = result.Actions.First().Local;
        var right = result.Actions.Last().Local;
        const double sagging = 2000 * 4 / 4;
        CheckAction(0, left[M3I]);
        CheckAction(sagging, left[M3J]);
        CheckAction(sagging, -right[M3I]);
        CheckAction(0, right[M3J]);
        CheckAction(4000, result.Base[Fz]);
    }

    [Fact]
    public void CantileverTipLoadSigns()
    {
        // The root lump adds 1 kN to the support reaction but no bending.
        var model = new Building([new("A", "L", default, Fixed), new("B", "L", East * 2)],
            [Segment("AB", 0, 1)], []);
        var result = new BuildingAnalysis().Solve(model, modes: 0);
        var local = Assert.Single(result.Actions).Local;
        CheckAction(1000, local[V2I]);
        CheckAction(-1000, local[V2J]);
        CheckAction(-2000, -local[M3I]);
        CheckAction(0, local[M3J]);
        CheckAction(2000, result.Reactions[Fz]);
        CheckAction(-2000, result.Reactions[My]);
    }
}
