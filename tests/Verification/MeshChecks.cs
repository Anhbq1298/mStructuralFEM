using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Xunit;

namespace Verification;

/// <summary>Automatic mesh: geometry first, then structural results against closed forms and equilibrium.</summary>
public sealed class MeshChecks
{
    private static V3 P(double x, double y, double z = 0) => new(x, y, z);

    private static double Area(Building b, ShellQuad q)
    {
        V3 At(int i) => b.Nodes[i].Position;
        return (At(q.K) - At(q.I)).Cross(At(q.L) - At(q.J)).Length() / 2;
    }

    // Every inner edge belongs to two quads. An edge used once must lie on the outline of the floor or of an opening.
    private static void Conforming(Building b, double area, Func<V3, bool> onRim)
    {
        Assert.Equal(area, b.Quads.Sum(q => Area(b, q)), area * 1e-9);
        var edges = b.Quads.SelectMany(q => new[] { (q.I, q.J), (q.J, q.K), (q.K, q.L), (q.L, q.I) }).ToArray();
        Assert.Equal(edges.Length, edges.Distinct().Count());
        foreach (var edge in edges.GroupBy(e => (Math.Min(e.Item1, e.Item2), Math.Max(e.Item1, e.Item2))).Where(g => g.Count() == 1))
        {
            Assert.True(onRim((b.Nodes[edge.Key.Item1].Position + b.Nodes[edge.Key.Item2].Position) * 0.5), "Open edge inside the area.");
        }
    }

    private static Func<V3, bool> Rim(params V3[][] shapes) => p => shapes.Any(shape => shape.Where((a, i) =>
    {
        var edge = shape[(i + 1) % shape.Length] - a;
        double t = Math.Clamp((p - a).Dot(edge) / edge.Dot(edge), 0, 1);
        return (p - a - edge * t).Length() < 1e-3;
    }).Any());

    [Fact]
    public void RectangleGivesUnitSquaresAtExactPlaces()
    {
        V3[] floor = [P(0, 0, 3), P(6, 0, 3), P(6, 4, 3), P(0, 4, 3)];
        var (b, report) = Meshing.Compile(new MeshModel().Floor("S", floor).Build());
        Assert.Equal(24, b.Quads.Length);
        var found = b.Nodes.Select(n => n.Position).OrderBy(p => Math.Round(p.X)).ThenBy(p => p.Y).ToArray();
        var expected = Enumerable.Range(0, 7).SelectMany(x => Enumerable.Range(0, 5).Select(y => P(x, y, 3))).ToArray();
        Assert.Equal(expected.Length, found.Length);
        Assert.All(expected.Zip(found), p => Assert.InRange((p.First - p.Second).Length(), 0, 1e-12));
        Conforming(b, 24, Rim(floor));
        Assert.Equal((0, 90d), (report!.BelowTarget, Math.Round(report.MinimumAngle, 6)));
    }

    // The beam is cut into parts and the wall into quads. Every result row still points at the object it was drawn as.
    [Fact]
    public void ResultsPointAtTheObjectsTheyCameFrom()
    {
        var model = new MeshModel().Floor("S", P(0, 0, 3), P(6, 0, 3), P(6, 5, 3), P(0, 5, 3)).Wall("W", P(0, 0), P(6, 0), P(6, 0, 3), P(0, 0, 3))
            .Line(P(0, 2, 3), P(6, 3, 3)).Line(P(6, 5), P(6, 5, 3)).Build();
        model = model with { Points = [.. model.Points.Select(p => p.Position.Z == 0 ? p with { Restraints = Restraint.Fixed } : p)] };
        var b = Meshing.Build(model);
        var store = new BuildingAnalysis().Solve(b, 0).Store;
        var points = model.Points.ToDictionary(p => p.Id, p => p.Position);
        Assert.True(b.Frames.Length > model.Frames.Length);
        foreach (var row in store.Frames)
        {
            var owner = model.Frames.Single(f => f.Id == row.Object);
            var part = b.Frames.Single(f => f.Id == row.Element);
            foreach (int node in new[] { part.I, part.J })
            {
                Assert.Equal(0, (b.Nodes[node].Position - points[owner.I]).Cross((points[owner.J] - points[owner.I]).Unit()).Length(), 1e-9);
            }
        }
        foreach (var (row, quad) in store.Shells.Zip(b.Quads)) Assert.Equal(quad.Section, model.Areas.Single(a => a.Id == row.Object).Section.Value);
        Assert.Equal(2, store.Shells.Select(s => s.Object).Distinct().Count());
    }

    [Fact]
    public void BeamsWallsAndSlabShareNodes()
    {
        // A beam that stops inside the slab, a beam that crosses it, and a wall on one edge.
        V3[] floor = [P(0, 0, 3), P(6, 0, 3), P(6, 5, 3), P(0, 5, 3)];
        var model = new MeshModel().Floor("S", floor).Wall("W", P(0, 0), P(6, 0), P(6, 0, 3), P(0, 0, 3))
            .Line(P(0, 2, 3), P(6, 3, 3)).Line(P(3.3, 0, 3), P(3.3, 1.2, 3)).Build();
        var (b, _) = Meshing.Compile(model);
        var slab = b with { Quads = [.. b.Quads.Where(q => q.Section == "S")] };
        Conforming(slab, 30, Rim(floor));
        var corners = b.Quads.SelectMany(q => new[] { (q.I, q.J), (q.J, q.K), (q.K, q.L), (q.L, q.I) }).Select(e => (Math.Min(e.Item1, e.Item2), Math.Max(e.Item1, e.Item2))).ToHashSet();
        Assert.All(b.Frames, f => Assert.Contains((Math.Min(f.I, f.J), Math.Max(f.I, f.J)), corners));
        // The common edge has the same nodes on both sides.
        int[] On(string section) => [.. b.Quads.Where(q => q.Section == section).SelectMany(q => new[] { q.I, q.J, q.K, q.L }).Distinct()
            .Where(i => b.Nodes[i].Position.Y == 0 && b.Nodes[i].Position.Z == 3).Order()];
        Assert.Equal(On("S"), On("W"));
        Assert.True(On("S").Length >= 7);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void IrregularFloorsStayConformingAndKeepTheirArea(int seed)
    {
        var random = new Random(seed);
        double Next(double low, double high) => low + (high - low) * random.NextDouble();
        // A skewed outline, ten columns, two beams and an opening.
        V3[] floor = [P(0, 0, 3), P(Next(17, 20), Next(-1, 1), 3), P(Next(17, 20), Next(11, 14), 3), P(Next(-1, 1), Next(11, 14), 3)];
        double x = Next(4, 12), y = Next(3, 8), turn = Next(0, 1.5);
        V3[] hole = [.. new[] { (-1d, -0.7), (1d, -0.7), (1d, 0.7), (-1d, 0.7) }.Select(c =>
            P(x + c.Item1 * Math.Cos(turn) - c.Item2 * Math.Sin(turn), y + c.Item1 * Math.Sin(turn) + c.Item2 * Math.Cos(turn), 3))];
        var work = new MeshModel(0.8).Floor("S", floor).Opening(hole);
        var columns = new List<V3>();
        while (columns.Count < 10)
        {
            var p = P(Next(1.5, 15.5), Next(1.5, 9.5), 3);
            if ((p - P(x, y, 3)).Length() < 2 || columns.Any(c => (c - p).Length() < 1.5)) continue;
            columns.Add(p);
            work.Line(p with { Z = 0 }, p);
        }
        work.Line(columns[0], columns[1]).Line(columns[2], columns[3]);
        var model = work.Build();
        var (b, report) = Meshing.Compile(model);
        double area = 0;
        for (int i = 0; i < 4; i++) area += (floor[i].X * floor[(i + 1) % 4].Y - floor[(i + 1) % 4].X * floor[i].Y) / 2;
        Conforming(b, area - 2 * 1.4, Rim(floor, hole));
        Assert.All(columns, c => Assert.Contains(b.Quads, q => new[] { q.I, q.J, q.K, q.L }.Any(i => (b.Nodes[i].Position - c).Length() < 1e-9)));
        Assert.Equal(b.Quads.Length, report!.ShellElements);
        Assert.True(report.MinimumAngle > 0 && report.MaximumAngle < 180);
        // The same input gives the same mesh.
        var again = Meshing.Compile(model).Building;
        Assert.Equal(b.Nodes.ToArray(), again.Nodes.ToArray());
        Assert.Equal(b.Quads.ToArray(), again.Quads.ToArray());
    }

    [Fact]
    public void RegularFlatSlabMeetsEveryShapeTarget()
    {
        // Three by three bays of 6 m with a 1.5 m overhang and no beams.
        var work = new MeshModel(0.75).Floor("S", P(0, 0, 3), P(21, 0, 3), P(21, 21, 3), P(0, 21, 3));
        foreach (int i in Enumerable.Range(0, 16)) work.Line(P(1.5 + 6 * (i % 4), 1.5 + 6 * (i / 4)), P(1.5 + 6 * (i % 4), 1.5 + 6 * (i / 4), 3));
        var (b, report) = Meshing.Compile(work.Build());
        Assert.Equal((28 * 28, 0), (b.Quads.Length, report!.BelowTarget));
    }

    private static JointLoad Force(int node, double x = 0, double y = 0, double z = 0) => new(node, x, y, z);

    private static BuildingResult Solve(Building b, double gravity, params ImmutableArray<JointLoad> loads) =>
        new BuildingAnalysis().Solve(b, new AnalysisRequest(0, Tangent.Elastic, StabilityCheck.None) { Gravity = gravity, Loads = loads });

    private static int Node(Building b, V3 p) => Enumerable.Range(0, b.Nodes.Length).MinBy(i => (b.Nodes[i].Position - p).Length());

    [Theory]
    [InlineData(0, 2)]
    [InlineData(0, 1)]
    [InlineData(57, 1)]
    public void TallWallDeflectsLikeABeamInAnyDirection(double degrees, double size)
    {
        // Length 4, height 20, thickness 0.2, held along the base. Poisson ratio 0 leaves beam theory with shear as the answer.
        var way = P(Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180));
        var work = new MeshModel(size, 0, 0.2, 20);
        work.Wall("W", P(0, 0), way * 4, way * 4 + P(0, 0, 20), P(0, 0, 20));
        work.Joint(P(0, 0), Restraint.Fixed);
        work.Joint(way * 4, Restraint.Fixed);
        var b = Meshing.Build(work.Build());
        Assert.Equal((int)(4 / size) + 1, b.Nodes.Count(n => n.Restraints == 63));
        const double load = 1e5;
        int[] top = [.. Enumerable.Range(0, b.Nodes.Length).Where(i => b.Nodes[i].Position.Z == 20)];
        var result = Solve(b, 0, [.. top.Select(i => Force(i, way.X * load / top.Length, way.Y * load / top.Length))]);
        int tip = Node(b, way * 2 + P(0, 0, 20));
        double moved = result.U[6 * tip] * way.X + result.U[6 * tip + 1] * way.Y;
        double inertia = 0.2 * 64 / 12, shear = MeshModel.E / 2 * 0.8 * 5 / 6;
        double exact = load * 8000 / (3 * MeshModel.E * inertia) + load * 20 / shear;
        Assert.InRange(moved / exact, 0.985, 1.005);
        Assert.Equal(-load, result.Base[0] * way.X + result.Base[1] * way.Y, 1e-3);
    }

    [Fact]
    public void PlateUnderItsWeightMatchesTheSeriesSolution()
    {
        // Simply supported along all edges by the supports of its corners. Side 4, thickness 0.05.
        var work = new MeshModel(0.25, 0.3, 0.05).Floor("S", P(0, 0, 3), P(4, 0, 3), P(4, 4, 3), P(0, 4, 3));
        foreach (var p in new[] { P(0, 0, 3), P(4, 0, 3), P(4, 4, 3), P(0, 4, 3) }) work.Joint(p, Restraint.U1 | Restraint.U2 | Restraint.U3);
        var b = Meshing.Build(work.Build());
        var result = Solve(b, 1);
        double d = MeshModel.E * Math.Pow(0.05, 3) / (12 * 0.91);
        double exact = 0.00406235 * MeshModel.Weight * 0.05 * 256 / d;
        Assert.InRange(-result.U[6 * Node(b, P(2, 2, 3)) + 2] / exact, 0.99, 1.015);
        Assert.Equal(MeshModel.Weight * 0.05 * 16, result.Base[2], 1e-6);
        // Moment at the centre is 0.0479 q L^2.
        var centre = result.Store.Shells[Enumerable.Range(0, b.Quads.Length).MinBy(i => (b.Nodes[b.Quads[i].I].Position - P(2, 2, 3)).Length())];
        Assert.InRange(Math.Abs(centre.M11) / (0.0479 * MeshModel.Weight * 0.05 * 16), 0.95, 1.03);
    }

    [Fact]
    public void SplittingAFrameKeepsItsResults()
    {
        // The same inclined member with and without loose joints on it, with a release, offsets, a turned section and an eccentric line.
        static MeshModel Portal(bool split)
        {
            static FrameObject Detail(FrameObject f) => f with
            {
                Factors = new(Angle: 0.4, Iy: 0.7), Assignments = new(new(new(M3: 0), new(M2: 2e6)), new(0.15, 0.25, 0.5), 8)
            };
            var work = new MeshModel().Line(P(0, 0), P(0, 0, 3)).Line(P(0, 0, 3), P(5, 2, 2.4), Detail).Line(P(5, 2), P(5, 2, 2.4));
            work.Joint(P(0, 0), Restraint.Fixed);
            work.Joint(P(5, 2), Restraint.Fixed);
            if (split) foreach (double t in new[] { 0.3, 0.62 }) work.Joint(P(5 * t, 2 * t, 3 - 0.6 * t));
            return work;
        }
        var whole = Meshing.Build(Portal(false).Build());
        var parts = Meshing.Build(Portal(true).Build());
        Assert.Equal((3, 5), (whole.Frames.Length, parts.Frames.Length));
        double[] Corner(Building b)
        {
            int node = Node(b, P(5, 2, 2.4));
            return Solve(b, 0, new JointLoad(node, 3e4, -2e4, -5e4, 1e3, 2e3, 3e3)).U[(6 * node)..(6 * node + 6)].ToArray();
        }
        Assert.All(Corner(whole).Zip(Corner(parts)), p => Assert.Equal(p.First, p.Second, Math.Abs(p.First) * 1e-9 + 1e-15));
    }

    [Fact]
    public void FlatSlabWithOpeningCarriesItsNetWeightToTheColumns()
    {
        var work = new MeshModel(0.9).Floor("S", P(0, 0, 3), P(13, 0, 3), P(12, 9, 3), P(0, 9, 3)).Opening(P(5, 3, 3), P(7, 3, 3), P(7, 5, 3), P(5, 5, 3));
        foreach (var c in new[] { P(1, 1), P(6.3, 1.2), P(11, 1), P(1, 8), P(6, 7.8), P(11, 8) })
        {
            work.Line(c, c with { Z = 3 });
            work.Joint(c, Restraint.Fixed);
        }
        var result = Solve(Meshing.Build(work.Build()), 1);
        double slab = ((13d + 12) / 2 * 9 - 4) * 0.2 * MeshModel.Weight;
        double columns = 6 * 3 * 0.15 * MeshModel.Weight;
        Assert.Equal(slab + columns, result.Base[2], (slab + columns) * 1e-9);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(0.9)]
    public void ConcaveFloorIsMeshedInsideItsOutlineOnly(double size)
    {
        // U shape: 6 by 4 m with a notch of 2 by 3 m.
        V3[] outline = [P(0, 0, 3), P(6, 0, 3), P(6, 4, 3), P(4, 4, 3), P(4, 1, 3), P(2, 1, 3), P(2, 4, 3), P(0, 4, 3)];
        var work = new MeshModel(size).Floor("S", outline);
        foreach (var c in outline)
        {
            work.Line(c with { Z = 0 }, c);
            work.Joint(c with { Z = 0 }, Restraint.Fixed);
        }
        var b = Meshing.Build(work.Build());
        Assert.DoesNotContain(b.Quads, q => new[] { q.I, q.J, q.K, q.L }.Average(i => b.Nodes[i].Position.X) is > 2 and < 4 &&
            new[] { q.I, q.J, q.K, q.L }.Average(i => b.Nodes[i].Position.Y) > 1);
        double weight = (18 * 0.2 + 8 * 3 * 0.15) * MeshModel.Weight;
        Assert.Equal(weight, Solve(b, 1).Base[2], weight * 1e-9);
    }

    [Fact]
    public void FloorWithADiaphragmMovesAsOneBodyAtEveryMeshNode()
    {
        var work = new MeshModel(1.5).Floor("S", P(0, 0, 3), P(6, 0, 3), P(6, 6, 3), P(0, 6, 3)).Rigid("D1");
        foreach (var c in new[] { P(0, 0), P(6, 0), P(6, 6), P(0, 6) })
        {
            work.Line(c, c with { Z = 3 });
            work.Joint(c, Restraint.Fixed);
        }
        var b = Meshing.Build(work.Build());
        Assert.Equal(25, Assert.Single(b.Diaphragms).Nodes.Length);
        var u = Solve(b, 1, Force(Node(b, P(6, 0, 3)), 0, 1e5)).U;
        int[] floor = [.. b.Diaphragms[0].Nodes];
        double turn = u[6 * floor[0] + 5];
        foreach (int i in floor)
        {
            var d = b.Nodes[i].Position - b.Nodes[floor[0]].Position;
            Assert.Equal(u[6 * floor[0]] - turn * d.Y, u[6 * i], 1e-12);
            Assert.Equal(u[6 * floor[0] + 1] + turn * d.X, u[6 * i + 1], 1e-12);
        }
        Assert.True(turn > 0);
    }

    [Fact]
    public void ShearWallBuildingGivesModesAndMassPerPeriod()
    {
        var work = new MeshModel(1, 0.2, 0.2, 3, 6).Wall("W", P(0, 0), P(4, 0), P(4, 0, 3), P(0, 0, 3)).Wall("W", P(0, 0, 3), P(4, 0, 3), P(4, 0, 6), P(0, 0, 6))
            .Floor("S", P(0, 0, 3), P(4, 0, 3), P(4, 5, 3), P(0, 5, 3)).Floor("S", P(0, 0, 6), P(4, 0, 6), P(4, 5, 6), P(0, 5, 6));
        foreach (double x in new[] { 0, 4d })
        {
            work.Line(P(x, 5), P(x, 5, 3)).Line(P(x, 5, 3), P(x, 5, 6));
            work.Joint(P(x, 5), Restraint.Fixed);
            work.Joint(P(x, 0), Restraint.Fixed);
        }
        var b = Meshing.Build(work.Build());
        var result = new BuildingAnalysis().Solve(b, 3);
        double mass = (2 * 12 * 0.2 + 2 * 20 * 0.2 + 4 * 3 * 0.15) * MeshModel.Weight / 9.80665;
        Assert.Equal(mass, result.MassKg.Sum(), mass * 1e-9);
        Assert.True(result.Modes[0].Period > result.Modes[1].Period && result.Modes[0].Residual < 1e-7);
        Assert.Equal(5, MemberCatalog.Classify(b).Count(m => m.Family == MemberFamily.Shell) + 1);
    }

    [Fact]
    public void UnsuitableInputIsRejectedWithAReason()
    {
        V3[] floor = [P(0, 0, 3), P(6, 0, 3), P(6, 4, 3), P(0, 4, 3)];
        void Rejected(MeshModel work, string text) => Assert.Contains(text, Assert.Throws<InvalidDataException>(() => Meshing.Build(work.Build())).Message);
        Rejected(new MeshModel().Floor("S", floor).Opening(P(5, 1, 3), P(8, 1, 3), P(8, 2, 3), P(5, 2, 3)), "not inside one floor");
        Rejected(new MeshModel().Floor("D", floor).Line(floor[0], floor[1]).Line(floor[2], floor[3]).Opening(P(1, 1, 3), P(2, 1, 3), P(2, 2, 3), P(1, 2, 3)), "membrane");
        Rejected(new MeshModel(0.004).Floor("S", floor), "0.01");
        Rejected(new MeshModel().Wall("P", P(0, 0), P(4, 0), P(4, 0, 3), P(0, 0, 3)), "out of its plane");
        Assert.Throws<OperationCanceledException>(() => Meshing.Build(new MeshModel().Floor("S", floor).Build(), new CancellationToken(true)));
    }
}
