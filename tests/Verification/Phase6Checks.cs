using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Analysis.Meshing;
using Structural.Application.Interop;
using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace Verification;

public sealed class Phase6Checks(ITestOutputHelper log)
{
    private static readonly Elastic Material = new(30e9, .2, 24000);
    private static readonly WallTriangle Plate = new("S", 0, 1, 2, Material, .2, Bending: 1) { Thick = true };
    private static readonly ISurfaceFormulation Thick = ElementRegistry.Default.For(Plate);

    private void Near(string item, double expected, double actual, double abs = 1e-7, double rel = 1e-9)
    {
        double error = Math.Abs(expected - actual);
        log.WriteLine($"{item} {expected:G16} {actual:G16} abs {error:G4}");
        Assert.InRange(error, 0, abs + rel * Math.Abs(expected));
    }

    [Fact]
    public async Task VersionTwoRoundTripAndSpectrumSession()
    {
        var model = BuildingText.ParsePhysical(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
        var slab = new SlabSection(new("Slab"), model.Definitions.Materials.First().Id, .16);
        var floor = AreaObject.Floor(ObjectId.New(), "F1", new("L1"),
            [.. model.Points.Where(p => p.Story.Value == "L1").OrderBy(p => p.Label).Select(p => p.Id)], slab.Id);
        var session = new Session(model with
        {
            Definitions = model.Definitions with { ShellSections = model.Definitions.ShellSections.Add(slab) }
        });
        session.Execute(new DrawFloor(floor));
        var before = session.Document;
        session.Execute(new AssignAreaBehavior(floor.Id, slab.Id, ShellModelingType.ShellThick, "D1"));
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, session.Document);
            var copy = NativeBuilding.ReadPhysical(path);
            Assert.Equal(SnapshotEncoding.PhysicalDigest(session.Document), SnapshotEncoding.PhysicalDigest(copy));
            var mesh = Meshing.Build(copy);
            Assert.Equal(2, mesh.Panels.Count(p => p.Thick));
            Assert.Equal(4, Assert.Single(mesh.Diaphragms).Nodes.Length);
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Save(path, mesh));
            var spectrum = new Spectrum([0, 10], [1, 1], .05, 1, "SRSS");
            var output = await session.AnalyzeAsync(new BuildingAnalysis(), new ResponseSpectrumCase("RS", 6, spectrum));
            Assert.Equal(2, output!.Study.SpectrumPeaks!.Value.Length);
            Assert.True(output.Study.SpectrumPeaks.Value.All(peak => peak.ShearN > 0));
            Assert.Equal(6, output.Study.Result.Modes.Length);
            session.Undo();
            Assert.Null(session.Output);
            Assert.Same(before, session.Document);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void MitcPatch()
    {
        var a = new V3(2, 0, 0);
        var b = new V3(0, 1, 0);
        var matrix = Thick.Matrix(Plate, a, b);
        var motion = new double[18];
        motion[8] = 2;
        motion[4] = motion[10] = motion[16] = -1;
        for (int i = 0; i < 18; i++)
        {
            double value = 0;
            for (int j = 0; j < 18; j++)
            {
                Assert.Equal(matrix[i, j], matrix[j, i]);
                value += matrix[i, j] * motion[j];
            }
            Assert.InRange(Math.Abs(value), 0, 1e-6);
        }
        motion[4] = motion[16] = 0;
        motion[10] = -2;
        double rigidity = 30e9 * .008 / (12 * .96);
        var forces = Thick.Recover(Plate, a, b, motion);
        Near("M11", -rigidity, forces.M11);
        Near("M22", -.2 * rigidity, forces.M22);
        Near("V13 pure bend", 0, forces.V13);
        double energy = 0;
        for (int i = 0; i < 18; i++)
        for (int j = 0; j < 18; j++) energy += motion[i] * matrix[i, j] * motion[j];
        Near("Twice bending energy", rigidity, energy);
        Array.Clear(motion);
        motion[8] = .002;
        motion[14] = -.002;
        motion[6] = .002;
        motion[13] = -.0002;
        forces = Thick.Recover(Plate, a, b, motion);
        Near("V13", 12.5e9 * .2 * .001 * 5 / 6, forces.V13);
        Near("V23", -12.5e9 * .2 * .002 * 5 / 6, forces.V23);
        Near("F11", 6e6, forces.F11);
    }

    // Cylindrical bending. Tie equal w and Ry at a common x on the two long edges.
    private static double Strip(int count, double thickness)
    {
        var k = new Sparse(2 * count);
        var plate = Plate with { Thickness = thickness };
        double h = 1d / count;
        for (int cell = 0; cell < count; cell++)
        {
            void Add(V3 a, V3 b, int[] stations)
            {
                var local = Thick.Matrix(plate, a, b);
                int[] components = [2, 4, 8, 10, 14, 16];
                for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                {
                    int row = 2 * (stations[i / 2] - 1) + i % 2;
                    int column = 2 * (stations[j / 2] - 1) + j % 2;
                    if (row >= column && column >= 0) k.Add(row, column, local[components[i], components[j]]);
                }
            }
            Add(new(h, 0, 0), new(h, 1, 0), [cell, cell + 1, cell + 1]);
            Add(new(h, 1, 0), new(0, 1, 0), [cell, cell + 1, cell]);
        }
        var load = new double[2 * count];
        load[^2] = 1;
        return k.Factorize().Solve(load)[^2];
    }

    [Theory]
    [InlineData(.2)]
    [InlineData(.002)]
    public void StripConvergenceAndThinLimit(double t)
    {
        double bending = 4 * .96 / (30e9 * t * t * t);
        double shear = 6 / (5 * 12.5e9 * t);
        double previous = double.PositiveInfinity;
        foreach (int count in new[] { 2, 4, 8, 16 })
        {
            double actual = Strip(count, t);
            double relative = Math.Abs(actual / (bending + shear) - 1);
            log.WriteLine($"Strip {t} {count} reference {bending + shear:G16} actual {actual:G16} rel {relative:G8}");
            Assert.True(relative < previous * .26);
            previous = relative;
        }
        Assert.InRange(previous, 0, .001);
        if (t < .01) Near("Thin limit", bending, Strip(16, t), 0, .001);
    }

    private static Building Columns() => new(
        [new("A", "Base", new(-1, 0, 0), 63), new("B", "Base", new(1, 0, 0), 63),
         new("C", "Roof", new(-1, 0, 3), 28), new("D", "Roof", new(1, 0, 3), 28)],
        [new("C1", 0, 2, Material, .2, .3), new("C2", 1, 3, Material, .2, .3)], [])
        { Diaphragms = [new("Deck", [2, 3])] };

    [Fact]
    public void DiaphragmStaticModalAndDrift()
    {
        var model = Columns();
        var solver = new BuildingAnalysis();
        var response = solver.Solve(model, new AnalysisRequest(3, Loads: [new(2, Fx: 1000, Fy: 400)]));
        Near("FX", -1000, response.Base[0]);
        Near("FY", -400, response.Base[1]);
        Near("MZ", 400, response.Base[5]);
        Near("Rigid X", response.U[12], response.U[18], 1e-14);
        Near("Rigid Y", 2 * response.U[17], response.U[19] - response.U[13], 1e-14);
        Near("Translation", 500 * (27 / (12 * 30e9 * .00045) + 3 / (12.5e9 * .05)), response.U[12], 1e-14);
        var pd = solver.Solve(model, new AnalysisRequest(3, Tangent.StoryMass, StabilityCheck.StorySway));
        Assert.NotNull(pd.Stability);
        var first = response.Modes.MaxBy(m => m.Participation[0])!;
        var shifted = pd.Modes.MaxBy(m => m.Participation[0])!;
        Near("Frequency shift", 9.80665 / 3, Math.Pow(2 * Math.PI / first.Period, 2) - Math.Pow(2 * Math.PI / shifted.Period, 2));
        foreach (var a in response.Modes)
        foreach (var b in response.Modes)
        {
            double product = response.MassKg.Select((m, i) =>
                m * (a.Shape[6 * i] * b.Shape[6 * i] + a.Shape[6 * i + 1] * b.Shape[6 * i + 1])).Sum();
            Near("Modal mass", ReferenceEquals(a, b) ? 1 : 0, product, 1e-10);
        }
        Assert.Throws<InvalidDataException>(() => solver.Solve(model with { Diaphragms = [new("Bad", [0, 2])] }, 0));
    }

    [Theory]
    [InlineData(CombinationMethod.LinearAdd, 1, 1)]
    [InlineData(CombinationMethod.Envelope, -3, 4)]
    [InlineData(CombinationMethod.AbsAdd, -7, 7)]
    [InlineData(CombinationMethod.SRSS, -5, 5)]
    [InlineData(CombinationMethod.Range, -3, 4)]
    public void Combination(CombinationMethod method, double min, double max)
    {
        CaseBatch batch = new([new LinearStaticCase("A", 0, [new(2, Fx: 3)]),
            new LinearStaticCase("B", 0, [new(3, Fx: 2)])],
            [new("C", method, [new("A", 1), new("B", -2)])]);
        var runner = new CaseRegistry(new BuildingAnalysis());
        var result = runner.Run(Columns(), batch).Combinations["C"];
        Near("Min", min, result.Lower.Base[0]);
        Near("Max", max, result.Upper.Base[0]);
        Assert.Throws<InvalidDataException>(() => runner.Run(Columns(), batch with
            { Combinations = [new("C", method, [new("Missing", 1)])] }));
        Assert.Throws<OperationCanceledException>(() => runner.Run(Columns(), batch, new(true)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FloorTransfer(bool twoWay)
    {
        var model = PhysicalMigration.FromVersionOne(new(
            [new("A", "S", default, 63), new("B", "S", new(4, 0, 0), 63),
             new("C", "S", new(4, 2, 0), 63), new("D", "S", new(0, 2, 0), 63)],
            [new("B1", 0, 1, Material, .2, .3), new("B2", 2, 3, Material, .2, .3)], []));
        var points = model.Points;
        var frame = model.Frames[0] with { Assignments = new(Stations: new(3)) };
        var frames = model.Frames.SetItem(0, frame);
        if (twoWay)
        {
            frames = frames.Add(frame with { Id = ObjectId.New(), Label = "B3", I = points[1].Id, J = points[2].Id })
                .Add(frame with { Id = ObjectId.New(), Label = "B4", I = points[3].Id, J = points[0].Id });
        }
        var floor = AreaObject.Floor(ObjectId.New(), "F", new("S"), [.. points.Select(p => p.Id)], new("Slab"));
        var slab = new SlabSection(floor.Section, model.Definitions.Materials[0].Id, .1, ShellModelingType.Membrane);
        model = model with { Frames = frames, Areas = [floor], Definitions = model.Definitions with { ShellSections = [slab] } };
        var mesh = Meshing.Build(model);
        var result = new BuildingAnalysis().Solve(mesh, 0);
        double load = twoWay ? 1200 : 2400;
        Near("Load per m", -load, mesh.WeightSpans.Single(l => l.Frame == 0).Start.Z);
        Near("Base gravity", 19200 + (twoWay ? 12 : 8) * 1440, result.Base[2]);
        Near("Mass", result.WeightN / 9.80665, result.MassKg.Sum());
        // The beam adds its own 1440 N/m.
        load += 1440;
        Near("Hogging", -load * 16 / 12, result.Store.Frames[0].M3);
        Near("Sagging", load * 16 / 24, result.Store.Frames[1].M3);
        Near("Midspan shear", 0, result.Store.Frames[1].V2);
        Assert.Throws<InvalidDataException>(() => Meshing.Build(model with { Frames = [frame] }));
    }
}
