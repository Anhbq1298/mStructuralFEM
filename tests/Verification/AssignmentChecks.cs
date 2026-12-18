using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Analysis.Meshing;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Domain;
using Xunit;
using Xunit.Abstractions;

namespace Verification;

public sealed class AssignmentChecks(ITestOutputHelper log)
{
    private static readonly Elastic Material = new(30e9, .2, 24000);
    private static readonly Frame Beam = new("B1", 0, 1, Material, .2, .4);
    private static readonly V3 Span = new(4, 0, 0);

    private static Building Cantilever(Frame f) => new(
        [new("A", "S", default, 63), new("B", "S", Span)], [f], []);

    private void Check(string name, double expected, double actual, double absolute = 1e-8)
    {
        log.WriteLine($"{name} {expected:G17} {actual:G17} error {Math.Abs(expected - actual):G5}");
        Assert.InRange(Math.Abs(expected - actual), 0, absolute + 1e-10 * Math.Abs(expected));
    }

    [Fact]
    public async Task StaticApiReturnsRevisionBoundPhysicalStations()
    {
        var initial = PhysicalMigration.FromVersionOne(Cantilever(Beam));
        var api = new StructuralModel(new Session(initial));
        var id = initial.Frames.Single().Id;
        api.FrameObj.SetAssignments(id, new(Stations: new(3)));
        var load = new LinearStaticCase("Axial", Gravity: 0, Loads: [new(1, Fx: 10000)]);
        await api.Analyze.RunAnalysis(new BuildingAnalysis(), load);
        var forces = api.Results.FrameForce(id);
        Assert.Equal(api.Snapshot.Version, forces.Revision);
        Assert.Equal(load.Name, forces.CaseName);
        Assert.Equal(new double[] { 0, 2, 4 }, forces.Stations.Select(s => s.Station));
        foreach (var station in forces.Stations)
        {
            Check("Axial tension N", 10000, station.P);
        }
        api.Undo();
        Assert.Same(initial, api.Snapshot);
        Assert.Throws<InvalidOperationException>(() => api.Results.FrameForce(id));
        api.Redo();
        Assert.Equal(3, api.FrameObj.GetAssignments(id)!.Stations!.Count);
        Assert.Throws<InvalidOperationException>(() => api.Results.FrameForce(id));
    }

    [Fact]
    public void ReleasesAtEitherEndAndPartialFixity()
    {
        EndFixity[] releases = [new(P: 0), new(V2: 0), new(V3: 0), new(T: 0), new(M2: 0), new(M3: 0)];
        int[] global = [0, 2, 1, 3, 5, 4];
        for (int d = 0; d < 12; d++)
        {
            var spring = releases[d % 6];
            var ends = d < 6 ? new EndReleases(spring) : new EndReleases(J: spring);
            var matrix = AssignedFrame.Matrix(Span, Beam with { Assignments = new(ends) });
            int row = global[d % 6] + d / 6 * 6;
            for (int j = 0; j < 12; j++) Assert.Equal(0, matrix[row, j]);
        }
        var settings = new FrameAssignments(new(new(P: 1e8), new(P: 2e8)));
        var axial = AssignedFrame.Matrix(Span, Beam with { Assignments = settings });
        Check("Axial series", 1 / (4 / 2.4e9 + 1e-8 + 5e-9), axial[0, 0]);
        var pinned = AssignedFrame.Matrix(Span, Beam with { Assignments = new(EndReleases.PinnedI) });
        var reference = Elements.Beam(Span, Material, .2, .4, new(ReleaseI: true));
        for (int i = 0; i < 12; i++)
        for (int j = 0; j < 12; j++)
        {
            Assert.InRange(Math.Abs(pinned[i, j] - reference[i, j]), 0, 1e-8 + 1e-10 * Math.Abs(reference[i, j]));
        }
    }

    [Fact]
    public void RejectMechanismsBeforePublicationAndRoundTrip()
    {
        var physical = PhysicalMigration.FromVersionOne(Cantilever(Beam));
        var session = new Session(physical);
        var id = physical.Frames.Single().Id;
        FrameAssignments[] bad = [new(new(new(T: 0), new(T: 0))), new(new(new(V2: 0), new(V2: 0))),
            new(new(new(V3: 0, M2: 0), new(M2: 0))), new(new(new(P: -1))),
            new(Offsets: new(2, 2)), new(Offsets: new(0, 1, 1.1)), new(CardinalPoint: 12), new(Stations: new(1))];
        foreach (var item in bad)
        {
            var error = Assert.Throws<InvalidDataException>(() => session.Execute(new AssignFrameSettings(id, item)));
            Assert.Contains(item.Releases.Unstable() ? "MS1501" : "MS1502", error.Message);
            Assert.Same(physical, session.Document);
        }
        var settings = new FrameAssignments(new(new(M3: 1e6), new(V3: 0)), new(.25, .5, .8), 7, new(9));
        session.Execute(new AssignFrameSettings(id, settings));
        var pinned = new AssignReleases(id, true).Apply(session.Document);
        Assert.Equal(settings.Releases.J, pinned.Frames.Single().Assignments!.Releases.J);
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, session.Document);
            var copy = NativeBuilding.ReadPhysical(path);
            Assert.Equal(settings, Meshing.Build(copy).Frames.Single().Assignments);
            Assert.Equal(SnapshotEncoding.PhysicalDigest(session.Document), SnapshotEncoding.PhysicalDigest(copy));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Save(path, Meshing.Build(copy)));
        }
        finally
        {
            File.Delete(path);
        }
        session.Undo();
        Assert.Same(physical, session.Document);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(.5)]
    [InlineData(1)]
    public void CantileverFlexibilityAndFaceEquilibrium(double rigid)
    {
        var settings = new FrameAssignments(new(new(M3: 2e7)), new(.5, .25, rigid), 10, new(3));
        var result = new BuildingAnalysis().Solve(Cantilever(Beam with { Assignments = settings }), 0);
        const double load = 3840;
        double a = 4 - .5 * rigid;
        double b = .25 * rigid;
        double deflection = load * ((a * a * a - b * b * b) / (3 * 32e6)
            + (a - b) / (12.5e9 * .08 * 5 / 6) + 3.5 * 3.5 / 2e7);
        Check($"Tip {rigid}", -deflection, result.U[8], 1e-13);
        Check("Support", 2 * load, result.Base[2]);
        Assert.Equal([.5, 2.125, 3.75], result.Store.Frames.Select(r => r.Station));
        foreach (var row in result.Store.Frames)
        {
            Check("V2", -load, row.V2);
            Check("M3", -load * (4 - row.Station), row.M3);
        }
    }

    [Fact]
    public void CardinalPointArmsAndRigidRotation()
    {
        for (int point = 1; point <= 11; point++)
        {
            var f = Beam with { Assignments = new(Offsets: new(.2, .3, .75), CardinalPoint: point) };
            var k = AssignedFrame.Matrix(Span, f);
            double[] spin = [0, 0, 0, 0, 1, 0, 0, 0, -4, 0, 1, 0];
            for (int i = 0; i < 12; i++)
            {
                double residual = 0;
                for (int j = 0; j < 12; j++)
                {
                    Assert.Equal(k[i, j], k[j, i]);
                    residual += k[i, j] * spin[j];
                }
                Assert.InRange(Math.Abs(residual), 0, 1e-6);
            }
        }
        var result = new BuildingAnalysis().Solve(Cantilever(Beam with { Assignments = new(CardinalPoint: 1) }), 0);
        Check("Eccentric T", -384, result.Store.Frames[0].T);
        Check("Joint T", 0, result.Actions[0].Local[3]);
    }

    [Fact]
    public void ShellTensorRotationAndCubicEquilibrium()
    {
        var panel = new WallTriangle("S", 0, 1, 2, Material, .1);
        var membrane = ElementRegistry.Default.Membrane.Recover(panel, new(0, 1, 0), new(-1, 0, 0),
            [0, 0, 0, .001, -.0002, 0, -.001, 0, 0]);
        Check("F11", 3e6, membrane.F11);
        Check("F22", 0, membrane.F22);
        Check("F12", 1.25e6, membrane.F12);
        // w = x^3 - y^3. Normal slope varies at most linearly on every edge.
        var plate = ElementRegistry.Default.Dkt.Recover(panel with { Bending = 1 }, new(1, 0, 0), new(0, 1, 0),
            [0, 0, 0, 0, 0, 0, 0, 0, 1, 0, -3, 0, 0, 0, -1, -3, 0, 0]);
        double rigidity = 30e9 * .001 / (12 * .96);
        Check("M11", -1.6 * rigidity, plate.M11);
        Check("M22", 1.6 * rigidity, plate.M22);
        Check("M12", 0, plate.M12);
        Check("V13", -6 * rigidity, plate.V13);
        Check("V23", 6 * rigidity, plate.V23);
    }

    [Fact]
    public void SplitMemberPreservesBothSidesOfJointAndReversedSegment()
    {
        var model = Cantilever(Beam);
        model = model with
        {
            Nodes = model.Nodes.Add(new("Mid", "S", new(2, 0, 0))),
            Frames = [Beam with { Id = "A1", J = 2 }, Beam with { Id = "A2", I = 1, J = 2 }],
            Members = [new("Object", "S", "BEAM", "", [0, 1], [0, 1], 0)]
        };
        var rows = new BuildingAnalysis().Solve(model, 0).Store.Frames;
        Assert.All(rows, row => Assert.Equal("Object", row.Owner.Label));
        Assert.Equal([0d, 2, 2, 4], rows.Select(row => row.Station));
        Check("Left shear", -5760, rows[1].V2);
        Check("Right shear", -1920, rows[2].V2);
        Check("Continuous moment", -3840, rows[2].M3);
    }

    private sealed class Probe : IElementFormulation<Frame>
    {
        public int Calls { get; private set; }

        public double[,] Matrix(Frame element, V3 firstEdge, V3 secondEdge = default)
        {
            Calls++;
            return AssignedFrame.Matrix(firstEdge, element);
        }
    }

    [Fact]
    public void RegistryAndObjectResults()
    {
        var probe = new Probe();
        var model = Meshing.Build(BuildingText.ParsePhysical(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k"))));
        var result = new BuildingAnalysis(ElementRegistry.Default with { Frame = probe }).Solve(model, 0);
        Assert.Equal(model.Frames.Length, probe.Calls);
        Assert.Equal(2 * model.Frames.Length, result.Store.Frames.Length);
        Assert.Equal(model.Panels.Length, result.Store.Shells.Length);
        Assert.All(result.Store.Shells, row => Assert.Equal(MemberFamily.Shell, row.Owner.Family));
        Assert.Contains(result.Store.Shells.GroupBy(row => row.Owner), group => group.Count() > 1);
    }
}
