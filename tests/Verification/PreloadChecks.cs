using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Xunit;

namespace Verification;

/// <summary>Stiffness under axial load, against the closed forms of beam-columns and work integrals.</summary>
public sealed class PreloadChecks
{
    private const double E = 30e9;
    private const double Height = 4;
    private const double Push = 1000;
    private static readonly Elastic Material = new(E, 0, 0);
    private static readonly double Inertia = 0.3 * 0.2 * 0.2 * 0.2 / 12;
    private static double Critical => Math.PI * Math.PI * E * Inertia / (4 * Height * Height);

    // Bends about its weak axis, along global Y. Shear is stiff, so that the formulas for slender columns apply.
    private static Building Column(int parts, double height = Height)
    {
        var nodes = Enumerable.Range(0, parts + 1).Select(i => new FloorNode($"N{i}", "S", new(0, 0, height * i / parts), i == 0 ? 63 : 0));
        var frames = Enumerable.Range(0, parts).Select(i => new Frame($"C{i}", i, i + 1, Material, 0.2, 0.3, new(ShearY: 1e9, ShearZ: 1e9)));
        return new([.. nodes], [.. frames], []) { JointMasses = [new(parts, new(MY: 1000))] };
    }

    private static Preload Down(int node, double force) => new(new(Gravity: 0, Loads: [new(node, Fz: -force)]), 1e-9, "P");

    private static AnalysisRequest Side(int node, Preload preload, int modes = 0) =>
        new(modes, Tangent.Preload, Gravity: 0, Loads: [new(node, Fy: Push)]) { Preload = preload };

    /// <summary>Tip movement of a cantilever column with a side load, with k = sqrt(P / EI).</summary>
    private static double Tip(double force) => Math.Sqrt(force / (E * Inertia)) is var k ? Push / force * (Math.Tan(k * Height) / k - Height) : 0;

    [Theory]
    [InlineData(0.2)]
    [InlineData(0.8)]
    public void ColumnFollowsTheBeamColumnFormula(double share)
    {
        const int parts = 8;
        double force = share * Critical;
        var result = new BuildingAnalysis().Solve(Column(parts), Side(parts, Down(parts, force), 1));
        double tip = Tip(force);
        Assert.Equal(tip, result.U[6 * parts + 1], 1e-4 * tip);
        // Equilibrium of the moved column: base moment is H L + P tip.
        double k = Math.Sqrt(force / (E * Inertia));
        double moment = Push * Height + force * tip;
        Assert.Equal(Push * Math.Tan(k * Height) / k, moment, 1e-6);
        Assert.Equal(moment, Math.Abs(result.Reactions[3]), 2e-4 * moment);
        Assert.Equal(-Push, result.Base[1], 1e-6);
        Assert.Equal(0, result.Base[2], 1e-6);
        // Member moments agree with the curve at both ends of every element, so the recovered line closes.
        foreach (var (station, i) in result.Store.Frames.Select((s, i) => (s, i)))
        {
            double z = Height * ((i / 2) + i % 2) / parts;
            double expected = Push * Math.Sin(k * (Height - z)) / (k * Math.Cos(k * Height));
            Assert.Equal(expected, double.Hypot(station.M2, station.M3), 3e-4 * moment);
        }
        // One mass at the top moves on a spring of stiffness H / tip.
        Assert.Equal(2 * Math.PI * Math.Sqrt(1000 * tip / Push), result.Modes[0].Period, 1e-4);
    }

    [Fact]
    public void TheEulerLoadSeparatesStableFromUnstable()
    {
        var solver = new BuildingAnalysis();
        var below = solver.Solve(Column(8), Side(8, Down(8, 0.995 * Critical)));
        Assert.True(below.U[6 * 8 + 1] > 100 * Push * Math.Pow(Height, 3) / (3 * E * Inertia));
        var error = Assert.Throws<ArithmeticException>(() => solver.Solve(Column(8), Side(8, Down(8, 1.005 * Critical))));
        Assert.Contains("not stable under the P-Delta loads P", error.Message);
    }

    [Fact]
    public void TensionStiffensAndNoLoadChangesNothing()
    {
        var solver = new BuildingAnalysis();
        var request = Side(4, Down(4, 0));
        var plain = solver.Solve(Column(4), request with { Stiffness = Tangent.Elastic });
        Assert.Equal(plain.U.AsEnumerable(), solver.Solve(Column(4), request).U);
        double force = 3 * Critical;
        double k = Math.Sqrt(force / (E * Inertia));
        double tip = Push / force * (Height - Math.Tanh(k * Height) / k);
        Assert.Equal(tip, solver.Solve(Column(8), Side(8, Down(8, -force))).U[6 * 8 + 1], 2e-4 * tip);
    }

    /// <summary>The matrix is the work of the force on the slopes: rigid ends turn with the joints, the middle bends as a cubic.</summary>
    [Theory]
    [InlineData(0, 0, 10)]
    [InlineData(0.3, 0.5, 10)]
    [InlineData(0.2, 0.1, 3)]
    public void FrameMatrixEqualsTheWorkIntegral(double i, double j, int cardinal)
    {
        var span = new V3(2, 1, 3);
        var axes = Elements.Axes(span, 0.4);
        var frame = new Frame("F", 0, 1, Material, 0.2, 0.3, new(Angle: 0.4)) { Assignments = new(Offsets: new(i, j), CardinalPoint: cardinal) };
        var matrix = new FrameElement(frame, span, new FrameFormulation()).GeometricStiffness(new(5000));
        var random = new Random(3);
        double[] u = [.. Enumerable.Range(0, 12).Select(_ => random.NextDouble() - 0.5)];
        double work = 0;
        for (int a = 0; a < 12; a++)
        for (int b = 0; b < 12; b++)
        {
            Assert.Equal(matrix[a, b], matrix[b, a], 1e-9);
            work += u[a] * matrix[a, b] * u[b];
        }
        V3 Local(int at) => new(u[at] * axes[0].X + u[at + 1] * axes[0].Y + u[at + 2] * axes[0].Z,
            u[at] * axes[1].X + u[at + 1] * axes[1].Y + u[at + 2] * axes[1].Z, u[at] * axes[2].X + u[at + 1] * axes[2].Y + u[at + 2] * axes[2].Z);
        double clear = span.Length() - i - j;
        var (turnI, turnJ) = (Local(3), Local(9));
        var (endI, endJ) = (Local(0) + turnI.Cross(AssignedFrame.Arm(frame, false)), Local(6) + turnJ.Cross(AssignedFrame.Arm(frame, true)));
        double Slopes(double d1, double r1, double d2, double r2)
        {
            double sum = 0;
            const int steps = 2000;
            for (int s = 0; s < steps; s++)
            {
                double t = (s + 0.5) / steps;
                double slope = (6 * t * t - 6 * t) * (d1 - d2) / clear + (3 * t * t - 4 * t + 1) * r1 + (3 * t * t - 2 * t) * r2;
                sum += slope * slope * clear / steps;
            }
            return sum + i * r1 * r1 + j * r2 * r2;
        }
        double expected = 5000 * (Slopes(endI.Y, turnI.Z, endJ.Y, turnJ.Z) + Slopes(endI.Z, -turnI.Y, endJ.Z, -turnJ.Y));
        Assert.Equal(expected, work, 1e-5 * Math.Abs(expected));
    }

    [Fact]
    public void ReleasedFramesAndTrussesActAsStrings()
    {
        // A small turn of a held bar about its start moves its end by the turn times the length. It pushes back with P times the turn.
        var span = new V3(0, 0, 5);
        var pinned = new Frame("F", 0, 1, Material, 0.2, 0.3) { Assignments = new(new EndReleases(new(M2: 0, M3: 0), new(M2: 0, M3: 0))) };
        var frame = new FrameElement(pinned, span, new FrameFormulation()).GeometricStiffness(new(-800));
        var truss = new TrussElement(pinned, span).GeometricStiffness(new(-800));
        for (int d = 0; d < 2; d++)
        {
            Assert.Equal(-160, frame[6 + d, 6 + d], 1e-9);
            Assert.Equal(160, frame[6 + d, d], 1e-9);
            Assert.Equal(-160, truss[3 + d, 3 + d], 1e-9);
            Assert.Equal(160, truss[3 + d, d], 1e-9);
        }
        Assert.Equal(0, truss[5, 5], 1e-9);
        Assert.Equal(0, frame[4, 4], 1e-9);
    }

    /// <summary>A narrow wall strip is a column in both of its directions.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void WallStripLosesStiffnessLikeAColumn(bool triangles, bool across)
    {
        const int parts = 40;
        // The strip is slender in the direction that is checked.
        double width = across ? 0.4 : 0.2;
        double thick = across ? 0.2 : 0.4;
        var nodes = Enumerable.Range(0, 2 * (parts + 1)).Select(i => new FloorNode($"N{i}", "S", new(i % 2 * width, 0, Height * (i / 2) / parts), i < 2 ? 63 : triangles ? 16 : 0)).ToImmutableArray();
        var quads = Enumerable.Range(0, parts).Select(i => new ShellQuad($"W{i}", 2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2, Material, thick, Bending: 1, Drilling: true)).ToImmutableArray();
        var model = triangles
            ? new Building(nodes, [], [.. quads.SelectMany(q => new WallTriangle[] { new("W", q.I, q.J, q.K, Material, thick, Bending: 1), new("W", q.I, q.K, q.L, Material, thick, Bending: 1) })])
            : new Building(nodes, [], []) { Quads = quads };
        int top = 2 * parts;
        double inertia = across ? width * Math.Pow(thick, 3) / 12 : thick * Math.Pow(width, 3) / 12;
        double force = 0.5 * Math.PI * Math.PI * E * inertia / (4 * Height * Height);
        var loads = new AnalysisRequest(Gravity: 0, Loads: [new(top, Fz: -force / 2), new(top + 1, Fz: -force / 2)]);
        JointLoad Push(int node) => across ? new(node, Fy: 500) : new(node, Fx: 500);
        var request = new AnalysisRequest(Gravity: 0, Loads: [Push(top), Push(top + 1)]) { Preload = new(loads, 1e-8, "P") };
        var results = new BuildingAnalysis().SolveAll(model, [request, request with { Stiffness = Tangent.Preload }]);
        int axis = 6 * top + (across ? 1 : 0);
        double k = Math.Sqrt(force / (E * inertia));
        double expected = 3 * (Math.Tan(k * Height) - k * Height) / Math.Pow(k * Height, 3);
        Assert.Equal(expected, results[1].U[axis] / results[0].U[axis], 0.02 * expected);
    }

    [Fact]
    public void TheIterationFindsTheSharedForce()
    {
        // Two columns under one beam share a load that moves sideways. Their axial forces depend on the sway, so one pass is not enough.
        Building model = new([new("A", "S", default, 63), new("B", "S", new(5, 0, 0), 63), new("C", "S", new(0, 0, Height)), new("D", "S", new(5, 0, Height))],
            [new("C1", 0, 2, Material, 0.2, 0.3), new("C2", 1, 3, Material, 0.2, 0.3), new("B1", 2, 3, Material, 0.2, 0.3)], []);
        var loads = new AnalysisRequest(Gravity: 0, Loads: [new(2, Fx: 60000, Fz: -900000), new(3, Fz: -900000)]);
        var solver = new BuildingAnalysis();
        var result = solver.Solve(model, loads with { Stiffness = Tangent.Preload, Preload = new(loads, 1e-10, "G") });
        // The state repeats itself: moments about the base balance on the moved frame.
        double vertical = 0, moment = 0;
        for (int i = 0; i < 2; i++)
        {
            vertical += result.Reactions[6 * i + 2];
            moment += result.Reactions[6 * i + 4] - model.Nodes[i].Position.X * result.Reactions[6 * i + 2];
        }
        double loadMoment = 60000 * Height - 5 * -900000.0 + 900000 * (result.U[12] + result.U[18]);
        Assert.Equal(1800000, vertical, 1e-4);
        Assert.Equal(0, moment + loadMoment, 1e-6 * loadMoment);
        Assert.Throws<InvalidDataException>(() => solver.Solve(model, loads with { Stiffness = Tangent.Preload }));
    }
}
