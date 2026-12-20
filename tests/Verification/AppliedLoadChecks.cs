using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Xunit;

namespace Verification;

/// <summary>Assigned loads from the model to reactions and member forces, against closed forms and independent resultants.</summary>
public sealed class AppliedLoadChecks
{
    private const double E = 30e9;
    private const double G = 9.80665;
    private static readonly Elastic Material = new(E, 0.2, 0);
    private static readonly LoadPatternId Live = new("LIVE");

    private static BuildingResult Solve(Building building, ImmutableArray<FrameLoad> loads, ImmutableArray<JointMovement> moves = default) =>
        new BuildingAnalysis().Solve(building, new AnalysisRequest(Gravity: 0) { Frames = loads, Movements = moves.IsDefault ? [] : moves });

    private static Building Beam(double length, int end, Frame beam) =>
        new([new("A", "S", default, 63), new("B", "S", new(length, 0, 0), end)], [beam], []);

    // Shear is stiff, so that Euler-Bernoulli formulas apply.
    private static Frame Slender(FrameAssignments? settings = null) =>
        new("B", 0, 1, Material, 0.2, 0.3, new(ShearY: 1e9, ShearZ: 1e9)) { Assignments = settings };

    [Fact]
    public void EndMomentsFollowBeamFormulas()
    {
        const double l = 6, a = 2, b = 4, p = 5000, w = 3000;
        var point = Solve(Beam(l, 63, Slender()), [new(0, a, a, new(0, 0, -p), new(0, 0, -p))]);
        Assert.Equal(-p * a * b * b / (l * l), point.Reactions[4], 1e-3);
        Assert.Equal(p * b * b * (3 * a + b) / (l * l * l), point.Reactions[2], 1e-3);
        // Triangle from zero at A to w at B.
        var ramp = Solve(Beam(l, 63, Slender()), [new(0, 0, l, default, new(0, 0, -w))]);
        Assert.Equal(-w * l * l / 30, ramp.Reactions[4], 1e-3);
        Assert.Equal(w * l * l / 20, ramp.Reactions[10], 1e-3);
        // Propped by a release at B, and simply supported by two.
        var uniform = ImmutableArray.Create(new FrameLoad(0, 0, l, new(0, 0, -w), new(0, 0, -w)));
        var propped = Solve(Beam(l, 63, Slender(new(new(J: new(M3: 0))))), uniform);
        Assert.Equal(-w * l * l / 8, propped.Reactions[4], 1e-3);
        Assert.Equal(3 * w * l / 8, propped.Reactions[8], 1e-3);
        Assert.Equal(0, propped.Reactions[10], 1e-9);
        var simple = Solve(Beam(l, 63, Slender(new(new(new(M3: 0), new(M3: 0)), Stations: new(3)))), uniform);
        Assert.Equal(w * l * l / 8, simple.Store.Frames[1].M3, 1e-6);
        Assert.Equal(0, simple.Store.Frames[1].V2, 1e-6);
        // Settlement of one end.
        double inertia = 0.2 * 0.3 * 0.3 * 0.3 / 12;
        var settled = Solve(Beam(l, 63, Slender()), [], [new(1, new(0, 0, -0.01))]);
        Assert.Equal(-0.01, settled.U[8]);
        Assert.Equal(6 * E * inertia * 0.01 / (l * l), Math.Abs(settled.Reactions[4]), 1e-3);
        Assert.Equal(-12 * E * inertia * 0.01 / (l * l * l), settled.Reactions[8], 1e-3);
        Assert.Contains("restrained", Assert.Throws<InvalidDataException>(() => Solve(Beam(l, 0, Slender()), [], [new(1, new(0, 0, -0.01))])).Message);
    }

    /// <summary>One element with loads along it must move its ends as a chain of elements does.</summary>
    [Theory]
    [InlineData(0, 10, 0, 0, 0)]
    [InlineData(1, 10, 0, 0, 0)]
    [InlineData(2, 3, 0, 0, 0)]
    [InlineData(3, 10, 0.3, 0.5, 0.5)]
    [InlineData(4, 7, 0.4, 0.2, 1)]
    [InlineData(5, 1, 0.25, 0.35, 0)]
    public void OneElementEqualsAChain(int seed, int cardinal, double offsetI, double offsetJ, double rigid)
    {
        var random = new Random(seed);
        var end = new V3(3.1, 1.7, seed % 2 == 0 ? 2.2 : 0.4);
        double length = end.Length();
        var releases = seed switch
        {
            0 => default,
            1 => new EndReleases(new(M3: 0), new(T: 2e6, M2: 0)),
            2 => new(new(P: 4e7, M2: 3e6), new(V2: 5e6)),
            3 => new(new(M2: 0, M3: 0), new(M2: 0, M3: 0)),
            4 => new(new(V3: 0), new(M3: 4e6)),
            _ => new EndReleases(new(T: 0, M3: 2e6), new(M2: 0))
        };
        double[] cuts = [0, 0.31 * length, 0.55 * length, 0.8 * length, length];
        V3 Vector(double size) => new(size * (random.NextDouble() - 0.5), size * (random.NextDouble() - 0.5), size * (random.NextDouble() - 0.5));
        FrameLoad[] loads =
        [
            new(0, 0.1 * length, 0.9 * length, Vector(4000), Vector(4000)),
            new(0, 0, length, Vector(900), Vector(900), true),
            new(0, 0.55 * length, 0.8 * length, Vector(7000), Vector(7000)),
        ];
        var force = Vector(20000);
        var moment = Vector(6000);
        var factors = new FrameFactors(0.9, 0.7, 1.3, 0.6, 0.8, 1.2, 0.4);
        Frame Part(int i, int j, FrameAssignments settings) => new($"P{i}", i, j, Material, 0.25, 0.45, factors) { Assignments = settings };
        FloorNode[] ends = [new("A", "S", default, 63), new("B", "S", end, seed == 3 ? 63 : 0b100100)];
        var whole = new Building([.. ends], [Part(0, 1, new(releases, new(offsetI, offsetJ, rigid), cardinal))], []);
        var one = Solve(whole, [.. loads, new(0, cuts[2], cuts[2], force, force), new(0, cuts[1], cuts[1], moment, moment, true)]);

        int[] path = [0, 2, 3, 4, 1];
        var chain = new Building([.. ends, .. cuts[1..4].Select((x, i) => new FloorNode($"N{i}", "S", end * (x / length)))],
            [.. Enumerable.Range(0, 4).Select(n => Part(path[n], path[n + 1], new(new(n == 0 ? releases.I : default, n == 3 ? releases.J : default),
                new(n == 0 ? offsetI : 0, n == 3 ? offsetJ : 0, rigid), cardinal)))], []);
        var pieces = new List<FrameLoad>();
        foreach (var load in loads)
        {
            for (int n = 0; n < 4; n++)
            {
                double low = Math.Max(load.From, cuts[n]), high = Math.Min(load.To, cuts[n + 1]);
                if (high <= low) continue;
                V3 At(double x) => load.Start + (load.End - load.Start) * ((x - load.From) / (load.To - load.From));
                pieces.Add(new(n, low - cuts[n], high - cuts[n], At(low), At(high), load.Moment));
            }
        }
        var many = new BuildingAnalysis().Solve(chain, new AnalysisRequest(Gravity: 0,
            Loads: [new(3, force.X, force.Y, force.Z), new(2, Mx: moment.X, My: moment.Y, Mz: moment.Z)]) { Frames = [.. pieces] });
        for (int d = 0; d < 12; d++)
        {
            Assert.Equal(many.U[d], one.U[d], 1e-9 * many.U.Max(Math.Abs) + 1e-15);
            Assert.Equal(many.Reactions[d], one.Reactions[d], 1e-3);
        }
        // Section forces at the far end of the chain and of the element.
        var (last, only) = (many.Store.Frames[^1], one.Store.Frames[^1]);
        double[] a = [last.P, last.V2, last.V3, last.T, last.M2, last.M3], b = [only.P, only.V2, only.V3, only.T, only.M2, only.M3];
        Assert.All(a.Zip(b), x => Assert.Equal(x.First, x.Second, 1e-3));
    }

    [Fact]
    public void ReleasesThatCannotCarryALoadAreRejected()
    {
        var loose = Slender() with { Factors = new(ReleaseI: true), Assignments = null };
        // Stable for end loads: a pinned end and a fixed end.
        Assert.Equal(6000, Solve(Beam(4, 63, loose), [new(0, 1, 1, new(0, 0, -6000), new(0, 0, -6000))]).Base[2], 1e-6);
        Assert.Contains("MS1603", Assert.Throws<InvalidDataException>(() => Solve(Beam(4, 63, Slender()), [new(0, 1, 5, default, default)])).Message);
        Assert.Contains("MS1603", Assert.Throws<InvalidDataException>(() => Solve(Beam(4, 63, Slender()), [new(1, 1, 2, default, default)])).Message);
    }

    private static BuildingResult Run(PhysicalModel model, LoadPatternId pattern, out Building building)
    {
        building = Meshing.Build(model);
        var request = CaseFactory.Static(building, new("C", new(), [new PatternCaseLoad(pattern, 1)], new LinearStaticOptions())).Request();
        return new BuildingAnalysis().Solve(building, request);
    }

    private static PhysicalModel With(PhysicalModel model, params ImmutableArray<IModelCommand> commands)
    {
        var session = new Session(model);
        session.Execute(commands);
        return session.Document;
    }

    private static void Balanced((V3 Force, V3 Moment) loads, BuildingResult result)
    {
        double size = Math.Max(1, loads.Force.Length());
        for (int d = 0; d < 3; d++)
        {
            Assert.Equal(-loads.Force[d], result.Base[d], 1e-9 * size);
            Assert.Equal(-loads.Moment[d], result.Base[3 + d], 1e-8 * Math.Max(size, loads.Moment.Length()));
        }
    }

    private static readonly V3[] Plan = [new(0, 0, 3), new(6, 0, 3), new(6, 4, 3), new(0, 4, 3)];

    private static MeshModel Bay(double size = 1)
    {
        var model = new MeshModel(size);
        foreach (var p in Plan)
        {
            model.Joint(p with { Z = 0 }, Restraint.Fixed);
            model.Line(p with { Z = 0 }, p);
        }
        for (int i = 0; i < 4; i++) model.Line(Plan[i], Plan[(i + 1) % 4]);
        return model;
    }

    private static PhysicalModel Patterned(PhysicalModel model) =>
        With(model, new DefineLoadPattern(new(Live, LoadPatternType.Live, 0)), new DefineUniformLoadSet(new("Office", [new(Live, 1500)])));

    [Theory]
    [InlineData("S", true)]
    [InlineData("S", false)]
    [InlineData("D", true)]
    [InlineData("D", false)]
    public void EveryObjectLoadReachesTheGround(string slab, bool mesh)
    {
        var model = Patterned(Bay().Floor(slab, Plan).Build());
        if (!mesh) model = model with { Definitions = model.Definitions with { Mesh = null } };
        var beam = ImmutableArray.Create(model.Frames[4].Id);
        var column = ImmutableArray.Create(model.Frames[1].Id);
        var floor = ImmutableArray.Create(model.Areas[0].Id);
        model = model with { Frames = model.Frames.SetItem(4, model.Frames[4] with { Factors = new(Angle: 0.3), Assignments = new(CardinalPoint: 8) }) };
        model = With(model,
            new AssignFrameDistributedLoad(beam, Live, LoadEditMode.Add, LoadDirection.Gravity, 1000, 4000, 0.1, 0.8),
            new AssignFrameDistributedLoad(beam, Live, LoadEditMode.Add, LoadDirection.Local3, 700, 700),
            new AssignFrameDistributedLoad(beam, Live, LoadEditMode.Add, LoadDirection.Local1, 90, 50, Moment: true),
            new AssignFrameConcentratedLoad(beam, Live, LoadEditMode.Add, LoadDirection.GlobalY, 5000, 0.45),
            new AssignFrameConcentratedLoad(beam, Live, LoadEditMode.Add, LoadDirection.Local3, 800, 0.9, true),
            new AssignFrameConcentratedLoad(beam, Live, LoadEditMode.Add, LoadDirection.Local1, 300, 1),
            new AssignFrameDistributedLoad(column, Live, LoadEditMode.Add, LoadDirection.Local2, 2000, 500),
            new AssignPointForce([model.Points[1].Id], Live, LoadEditMode.Add, new(100, 200, -300), new(40, 50, 60)),
            new AssignAreaUniformLoad(floor, Live, LoadEditMode.Add, LoadDirection.Gravity, 2500),
            new AssignAreaUniformLoad(floor, Live, LoadEditMode.Add, LoadDirection.GlobalX, 30));
        var expected = LoadResultant.Of(model);
        Assert.Equal(-(2500 * 24 + 300 + 2500 * 0.7 * 6 + 700 * 6 * Math.Sin(0.3)), expected.Force.Z, 1e-8);
        Balanced(expected, Run(model, Live, out _));
        // A load set adds to the direct load.
        var more = With(model, new AssignAreaLoadSet(floor, "Office"));
        Assert.Equal(-expected.Force.Z + 1500 * 24, Run(more, Live, out var building).Base[2], 1e-6);
        Assert.Equal(slab == "S" && mesh ? 24 : 0, building.Quads.Length);
    }

    private static PhysicalModel Floor(GravityDistribution? distribution, double degrees = 0)
    {
        var model = Patterned(Bay(10).Floor("D", Plan).Build());
        var section = (SlabSection)model.Definitions.ShellSections.Single(s => s.Id.Value == "D");
        model = model with { Areas = [model.Areas[0] with { LocalAxisDegrees = degrees }] };
        return With(model, new DefineShellSection(section with { Distribution = distribution }),
            new AssignAreaUniformLoad([model.Areas[0].Id], Live, LoadEditMode.Add, LoadDirection.Gravity, 1000));
    }

    private static double OnBeam(Building b, int frame) =>
        b.Patterns.Single(p => p.Pattern == Live).Frames.Where(l => l.Frame == frame).Sum(l => -(l.Start.Z + l.End.Z) / 2 * (l.To - l.From));

    [Fact]
    public void FloorsShareTheirLoadByTheSection()
    {
        // Beams 4 and 6 are 6 m long, 5 and 7 are 4 m long.
        double[] Beams(GravityDistribution? d, double degrees = 0)
        {
            var model = Floor(d, degrees);
            var result = Run(model, Live, out var building);
            Balanced(LoadResultant.Of(model), result);
            return [.. Enumerable.Range(4, 4).Select(i => OnBeam(building, i))];
        }
        void Near(double[] expected, double[] actual) => Assert.All(expected.Zip(actual), x => Assert.Equal(x.First, x.Second, 1e-6));
        Near([6000, 6000, 6000, 6000], Beams(null));
        Near([0, 12000, 0, 12000], Beams(GravityDistribution.OneWay));
        Near([12000, 0, 12000, 0], Beams(GravityDistribution.OneWay, 90));
        Near([8000, 4000, 8000, 4000], Beams(GravityDistribution.TwoWay));
        Near([0, 0, 0, 0], Beams(GravityDistribution.Direct));
        // Peak of the trapezoid is q times half of the short side.
        var two = Meshing.Build(Floor(GravityDistribution.TwoWay)).Patterns.Single(p => p.Pattern == Live).Frames;
        Assert.Equal(2000, two.Where(l => l.Frame == 4).Max(l => -l.Start.Z), 1e-9);
        // The weight of the floor takes the same way: 24 m2 of 0.2 m.
        var gravity = new BuildingAnalysis().Solve(Meshing.Build(Floor(GravityDistribution.TwoWay)), 0);
        Assert.Equal(MeshModel.Weight * (24 * 0.2 + 0.15 * (4 * 3 + 20)), gravity.Base[2], 1e-5);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(35)]
    [InlineData(90)]
    public void OneWayFloorsOfAnyConvexShapeKeepTheMoment(double degrees)
    {
        V3[] shape = [new(0, 0, 3), new(5, -1, 3), new(8, 2, 3), new(4, 6, 3), new(-1, 3, 3)];
        var built = new MeshModel(10);
        for (int i = 0; i < 5; i++)
        {
            built.Joint(shape[i] with { Z = 0 }, Restraint.Fixed);
            built.Line(shape[i] with { Z = 0 }, shape[i]);
            // Two beams share one of the edges.
            var (a, b) = (shape[i], shape[(i + 1) % 5]);
            if (i != 2) built.Line(a, b);
            else built.Line(a, (a + b) * 0.5).Line(b, (a + b) * 0.5);
        }
        var model = Patterned(built.Floor("D", shape).Build());
        var section = (SlabSection)model.Definitions.ShellSections.Single(s => s.Id.Value == "D");
        model = With(model with { Areas = [model.Areas[0] with { LocalAxisDegrees = degrees }] }, new DefineShellSection(section with { Distribution = GravityDistribution.OneWay }),
            new AssignAreaUniformLoad([model.Areas[0].Id], Live, LoadEditMode.Add, LoadDirection.Gravity, 1000));
        Balanced(LoadResultant.Of(model), Run(model, Live, out _));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.4, 0)]
    [InlineData(0, 1)]
    public void DecksCanMeetWithoutABeam(double degrees, double skew)
    {
        // Two panels span along X between beams. The edge between them has none, and it can run at an angle.
        V3 a = new(0, 2 - skew / 2, 3), b = new(6, 2 + skew / 2, 3);
        var built = new MeshModel(10);
        foreach (var p in Plan) built.Joint(p with { Z = 0 }, Restraint.Fixed);
        foreach (var p in Plan) built.Line(p with { Z = 0 }, p);
        built.Line(Plan[0], a).Line(a, Plan[3]).Line(Plan[1], b).Line(b, Plan[2]).Line(Plan[0], Plan[1]).Line(Plan[2], Plan[3]);
        var model = Patterned(built.Floor("D", Plan[0], Plan[1], b, a).Floor("D", a, b, Plan[2], Plan[3]).Build());
        var section = (SlabSection)model.Definitions.ShellSections.Single(s => s.Id.Value == "D");
        model = With(model with { Areas = [.. model.Areas.Select(x => x with { LocalAxisDegrees = degrees })] }, new DefineShellSection(section with { Distribution = GravityDistribution.OneWay }),
            new AssignAreaUniformLoad([model.Areas[0].Id], Live, LoadEditMode.Add, LoadDirection.Gravity, 1000));
        Balanced(LoadResultant.Of(model), Run(model, Live, out _));
        Assert.Equal(skew != 0, Meshing.Compile(model).Report!.Notes.Any(n => n.Contains("inside a deck")));
    }

    [Fact]
    public void WallsCarryFloorsAndMissingSupportsAreRejected()
    {
        V3[] ground = [.. Plan.Select(p => p with { Z = 0 })];
        var built = new MeshModel(1.5);
        built.Wall("W", ground[3], ground[0], Plan[0], Plan[3]).Wall("W", ground[1], ground[2], Plan[2], Plan[1]);
        foreach (var p in ground) built.Joint(p, Restraint.Fixed);
        var model = Patterned(built.Floor("D", Plan).Build());
        model = With(model, new AssignAreaUniformLoad([model.Areas[2].Id], Live, LoadEditMode.Add, LoadDirection.Gravity, 1000));
        Balanced(LoadResultant.Of(model), Run(model, Live, out var building));
        // 4 m of edge in 3 parts: the inner nodes carry 4/3 m times half of the span.
        var joints = building.Patterns.Single(p => p.Pattern == Live).Joints;
        Assert.Equal(8, joints.Length);
        Assert.Equal(1000 * 3 * 4 / 3d, joints.Max(j => -j.Fz), 1e-6);
        var section = (SlabSection)model.Definitions.ShellSections.Single(s => s.Id.Value == "D");
        var two = With(model, new DefineShellSection(section with { Distribution = GravityDistribution.TwoWay }));
        Assert.Contains("no beam or wall", Assert.Throws<InvalidDataException>(() => Meshing.Build(two)).Message);
    }

    private static PhysicalModel Deck(double size, DiaphragmRigidity rigidity, params ImmutableArray<IModelCommand> loads)
    {
        var model = Bay(size).Floor("S", Plan).Rigid("D1").Opening(new(1, 1, 3), new(2, 1, 3), new(2, 3, 3), new(1, 3, 3)).Build();
        model = With(model, new DefineDiaphragm(new("D1", rigidity)), new DefineLoadPattern(new(Live, LoadPatternType.Wind, 0)));
        return With(model, loads);
    }

    [Theory]
    [InlineData(DiaphragmRigidity.Rigid)]
    [InlineData(DiaphragmRigidity.SemiRigid)]
    public void DiaphragmLoadsKeepForceMomentAndPoint(DiaphragmRigidity rigidity)
    {
        IModelCommand Load(DiaphragmLoadPoint point) => new AssignDiaphragmLoad("D1", new("L1"), Live, LoadEditMode.Add, 7000, -4000, 2500, point, 5, 1.25);
        Building Compile(DiaphragmLoadPoint point) => Meshing.Build(Deck(1, rigidity, Load(point)));
        foreach (var point in Enum.GetValues<DiaphragmLoadPoint>())
        {
            var building = Compile(point);
            var pattern = building.Patterns.Single(p => p.Pattern == Live);
            V3 At(int n) => building.Nodes[n].Position;
            // All mesh nodes of the deck take part, weighted by mass.
            var deck = Enumerable.Range(0, building.Nodes.Length).Where(i => Math.Abs(At(i).Z - 3) < 1e-9).ToArray();
            double[] mass = [.. building.Input!.Mass];
            double total = deck.Sum(n => mass[n]);
            var centre = (X: deck.Sum(n => mass[n] * At(n).X) / total, Y: deck.Sum(n => mass[n] * At(n).Y) / total);
            // The hole is 1 by 2 m at (1.5, 2) in 6 by 4 m.
            var (x, y) = point switch
            {
                DiaphragmLoadPoint.CentreOfMass => centre,
                DiaphragmLoadPoint.GeometricCentre => ((24 * 3 - 2 * 1.5) / 22, 2),
                _ => (5, 1.25)
            };
            Assert.Equal(deck.Length, pattern.Joints.Length);
            Assert.Equal(7000, pattern.Joints.Sum(j => j.Fx), 7e-6);
            Assert.Equal(-4000, pattern.Joints.Sum(j => j.Fy), 4e-6);
            double turning = pattern.Joints.Sum(j => At(j.Node).X * j.Fy - At(j.Node).Y * j.Fx);
            double expected = 2500 + x * -4000 - y * 7000;
            Assert.Equal(expected, turning, 1e-9 * Math.Abs(expected));
            var request = CaseFactory.Static(building, new("C", new(), [new PatternCaseLoad(Live, 2)], new LinearStaticOptions())).Request();
            var result = new BuildingAnalysis().Solve(building, request);
            Balanced((new(14000, -8000, 0), new(3 * 8000, 3 * 14000, 2 * expected)), result);
        }
    }

    [Fact]
    public void EccentricityAddsAMomentAndMasslessDecksAreRejected()
    {
        // Four equal corner columns: the mass centre is (3, 2). Moving a force by e changes the shares by F e x / sum r2.
        static PhysicalModel Frame(params ImmutableArray<IModelCommand> loads)
        {
            var model = Bay(10).Build();
            model = With(model with { Points = [.. model.Points.Select(p => p.Position.Z > 0 ? p with { Diaphragm = "D1" } : p)] },
                new DefineDiaphragm(new("D1")), new DefineLoadPattern(new(Live, LoadPatternType.Wind, 0)));
            return With(model, loads);
        }
        IModelCommand Push(double y) => new AssignDiaphragmLoad("D1", new("L1"), Live, LoadEditMode.Add, 1000, 0, 0, DiaphragmLoadPoint.User, 3, y);
        var building = Meshing.Build(Frame(Push(2.2)));
        var joints = building.Patterns.Single(p => p.Pattern == Live).Joints;
        foreach (var j in joints)
        {
            var at = building.Nodes[j.Node].Position;
            double r2 = 4 * (9 + 4);
            Assert.Equal(250 + 200 * (at.Y - 2) / r2, j.Fx, 1e-9);
            Assert.Equal(-200 * (at.X - 3) / r2, j.Fy, 1e-9);
        }
        Assert.Contains("no floor", Assert.Throws<InvalidDataException>(() => Meshing.Build(Frame(new AssignDiaphragmLoad("D1", new("L1"), Live,
            LoadEditMode.Add, 1000, Point: DiaphragmLoadPoint.GeometricCentre)))).Message);
        var light = Frame(Push(2));
        light = light with { Frames = [.. light.Frames.Select(f => f with { MassModifier = 0 })] };
        Assert.Contains("no mass", Assert.Throws<InvalidDataException>(() => Meshing.Build(light)).Message);
    }

    [Fact]
    public void SupportsOfAMeshedWallSettleTogether()
    {
        V3[] wall = [new(0, 0, 0), new(4, 0, 0), new(4, 0, 3), new(0, 0, 3)];
        var built = new MeshModel(1).Wall("W", wall);
        built.Joint(wall[0], Restraint.Fixed);
        built.Joint(wall[1], Restraint.Fixed);
        var model = Patterned(built.Build());
        PhysicalModel Move(double left, double right, double turn) => With(model,
            new AssignPointDisplacement([model.Points[0].Id], Live, LoadEditMode.Add, new(0, 0, left), new(0, turn, 0)),
            new AssignPointDisplacement([model.Points[1].Id], Live, LoadEditMode.Add, new(0, 0, right), new(0, turn, 0)));
        // A rigid tilt of 0.001 rad leaves no forces.
        var tilt = Run(Move(-0.002, -0.006, 0.001), Live, out var building);
        Assert.True(building.Nodes.Length > 15);
        Assert.Equal(0, tilt.Reactions.Max(Math.Abs), 1e-2);
        Assert.Equal(0.003, tilt.U[6 * 2], 1e-9);
        Assert.True(Run(Move(0, -0.006, 0), Live, out _).Reactions.Max(Math.Abs) > 1e4);
        var free = With(model, new AssignPointDisplacement([model.Points[2].Id], Live, LoadEditMode.Add, new(0, 0, 0.001)));
        Assert.Contains("needs a restraint", Assert.Throws<InvalidDataException>(() => Meshing.Build(free)).Message);
    }

    [Fact]
    public void LoadsOfTheMassSourceBecomeMass()
    {
        var model = Floor(GravityDistribution.TwoWay);
        double plain = Meshing.Build(model).Input!.Mass.Sum();
        var loaded = Meshing.Build(With(model, new DefineMassSource(new("M") { Loads = [new(Live, 0.3)] }))).Input!.Mass;
        Assert.Equal(plain + 0.3 * 24000 / G, loaded.Sum(), 1e-6);
        var up = With(model, new DefineMassSource(new("M") { Loads = [new(Live, 1)] }),
            new AssignAreaUniformLoad([model.Areas[0].Id], Live, LoadEditMode.Replace, LoadDirection.GlobalZ, 90000));
        Assert.Contains("negative", Assert.Throws<InvalidDataException>(() => Meshing.Build(up)).Message);
    }

    [Fact]
    public void StationsShowTheSpanAndBothSidesOfAPointLoad()
    {
        var model = Patterned(Bay(10).Build());
        var beam = model.Frames[4];
        model = With(model with { Frames = model.Frames.SetItem(4, beam with { Assignments = new(new(new(M3: 0), new(M3: 0))) }) },
            new AssignFrameConcentratedLoad([beam.Id], Live, LoadEditMode.Add, LoadDirection.Gravity, 9000, 1 / 3d));
        var rows = Run(model, Live, out _).Store.Frames.Where(r => r.Object == beam.Id).ToArray();
        Assert.Equal(11, rows.Length);
        var pair = rows.Where(r => Math.Abs(r.Station - 2) < 1e-9).ToArray();
        Assert.Equal(2, pair.Length);
        Assert.Equal(9000, Math.Abs(pair[1].V2 - pair[0].V2), 1e-6);
        Assert.All(pair, r => Assert.Equal(9000 * 2 * 4 / 6d, r.M3, 1e-5));
    }

    [Fact]
    public void TurnedShellAxesSwapTheirForces()
    {
        var forces = new ShellForces(10, 20, 3, 4, 5, 6, 7, 8);
        var turned = forces.Turn(90);
        double[] expected = [20, 10, -3, 5, 4, -6, 8, -7];
        double[] actual = [turned.F11, turned.F22, turned.F12, turned.M11, turned.M22, turned.M12, turned.V13, turned.V23];
        Assert.All(expected.Zip(actual), x => Assert.Equal(x.First, x.Second, 1e-12));
        // The invariant and a hand value of Mohr's circle at 30 degrees.
        Assert.Equal(15 + -5 * 0.5 + 3 * Math.Sqrt(0.75), forces.Turn(30).F11, 1e-12);
    }

    [Fact]
    public void FrameWeightBendsTheFrame()
    {
        // 0.3 by 0.5 m of 25 kN/m3 is 3.75 kN/m on 6 m. Pinned ends give wL2/8 whatever the mesh is.
        foreach (double size in new[] { 10d, 1.5 })
        {
            var model = Bay(size).Build();
            var beam = model.Frames[4];
            model = model with { Frames = model.Frames.SetItem(4, beam with { Assignments = new(new(new(M3: 0), new(M3: 0))) }) };
            var result = new BuildingAnalysis().Solve(Meshing.Build(model), 0);
            Assert.Equal(3750 * 36 / 8d, result.Store.Frames.Where(r => r.Object == beam.Id).Max(r => r.M3), 1e-5);
            Assert.Equal(3750 * (4 * 3 + 20), result.Base[2], 1e-5);
        }
    }

    private static PhysicalModel Cantilever(Func<PointObject, PointObject> tip)
    {
        var built = new MeshModel(10);
        built.Joint(default, Restraint.Fixed);
        var model = Patterned(built.Line(default, new(4, 0, 0)).Build());
        return model with
        {
            Points = model.Points.SetItem(1, tip(model.Points[1])),
            Frames = [model.Frames[0] with { MassModifier = 0, WeightModifier = 0, Factors = new(ShearY: 1e9, ShearZ: 1e9) }]
        };
    }

    private const double Minor = E * 0.5 * 0.3 * 0.3 * 0.3 / 12;
    private const double Major = E * 0.3 * 0.5 * 0.5 * 0.5 / 12;

    [Fact]
    public void JointSpringsShareTheLoadAndReportTheirReaction()
    {
        const double k = 2e6, p = 10000;
        var model = Cantilever(t => t with { Springs = new(KZ: k) });
        model = With(model, new AssignPointForce([model.Points[1].Id], Live, LoadEditMode.Add, new(0, 0, -p)));
        var result = Run(model, Live, out _);
        double down = p / (k + 3 * Major / 64);
        Assert.Equal(-down, result.U[8], 1e-10);
        Assert.Equal(k * down, result.Reactions[8], 1e-5);
        Balanced(LoadResultant.Of(model), result);
        Assert.Contains("prepared", Assert.Throws<InvalidDataException>(() => Meshing.Build(Prepared(model))).Message);
    }

    private static PhysicalModel Prepared(PhysicalModel model)
    {
        var plain = Meshing.Build(model with { Points = [.. model.Points.Select(p => p with { Springs = null })] }) with { OwnSpans = [] };
        var migrated = Structural.Application.Interop.PhysicalMigration.FromVersionOne(plain);
        return migrated with { Points = migrated.Points.SetItem(1, migrated.Points[1] with { Springs = new(KZ: 1) }) };
    }

    [Fact]
    public void AddedJointMassVibratesInEveryDirection()
    {
        var model = Cantilever(t => t with { Mass = new(MY: 300, MZ: 700) });
        var modes = new BuildingAnalysis().Solve(Meshing.Build(model), 2).Modes;
        double[] expected = [2 * Math.PI * Math.Sqrt(300 * 64 / (3 * Minor)), 2 * Math.PI * Math.Sqrt(700 * 64 / (3 * Major))];
        Assert.All(expected.OrderDescending().Zip(modes), x => Assert.Equal(x.First, x.Second.Period, 1e-7));
        Assert.Equal(100, modes.Sum(m => m.Participation[1]), 1e-6);
        Assert.Equal(0, modes.Sum(m => m.Participation[0]), 1e-9);
    }

    [Fact]
    public void AddedMassOnARigidFloorKeepsModesOrthogonal()
    {
        var model = Bay(10).Build();
        model = With(model with
        {
            Points = [.. model.Points.Select((p, i) => p.Position.Z > 0 ? p with { Diaphragm = "D1", Mass = i == 2 ? new(MX: 9000, MY: 4000, IZ: 2500) : null } : p)]
        }, new DefineDiaphragm(new("D1")));
        var result = new BuildingAnalysis().Solve(Meshing.Build(model), 3);
        foreach (var a in result.Modes)
        foreach (var b in result.Modes)
        {
            Assert.Equal(ReferenceEquals(a, b) ? 1 : 0, result.Inertia.Select((m, i) => m * a.Shape[i] * b.Shape[i]).Sum(), 1e-8);
        }
        Assert.All(Enumerable.Range(0, 3), d => Assert.Equal(100, result.Modes.Sum(m => m.Participation[d]), 1e-6));
    }
}
