using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Xunit;
using static Structural.Core.Domain.TrussModel;

namespace Verification;

/// <summary>Axial members go through the same document, compiler and solver as every other model. Expected values are closed forms.</summary>
public sealed class TrussChecks
{
    private const Restraint Pin = Restraint.U1 | Restraint.U2 | Restraint.U3;
    private const double Area = 0.002;
    private const double E = 200e9;

    private static PhysicalModel Bar(Restraint end = Restraint.U2 | Restraint.U3) =>
        Create([new("1", default, Pin), new("2", new(2, 0, 0), end, new(10000, 0, 0))], [new("B1", "1", "2", Area, E)]);

    private static BuildingResult Solve(PhysicalModel model)
    {
        var building = Meshing.Build(model);
        return CaseFactory.Study(building, 0, Tangent.Elastic).Execute(new BuildingAnalysis(), building, default).Response;
    }

    private static double[] Forces(BuildingResult result) => [.. result.Actions.Select(a => a.Local[6])];

    [Fact]
    public void AxialBar()
    {
        var r = Solve(Bar());
        Assert.Equal(0.00005, r.U[6], 12);
        Assert.Equal(-10000, r.Reactions[0], 8);
        Assert.Equal(10000, Forces(r).Single(), 8);
        Assert.All(r.Store.Frames, s => Assert.Equal(10000, s.P, 8));
    }

    [Fact]
    public void SpaceTruss()
    {
        var r = Solve(Example());
        Assert.All(Forces(r), x => Assert.Equal(-10000 * Math.Sqrt(22), x, 7));
        Assert.Equal(-120000 * Math.Pow(22, 1.5) / (36 * 4e8), r.U[26], 12);
        Assert.Equal(120000, r.Base[2], 7);
    }

    [Fact]
    public void PlaneTruss()
    {
        var r = Solve(Create([new("1", default, Pin), new("2", new(2, 0, 0), Pin), new("3", new(1, 0, 1), Restraint.U2, new(0, 0, -1000))],
            [new("B1", "1", "3", Area, E), new("B2", "2", "3", Area, E)]));
        Assert.All(Forces(r), v => Assert.Equal(-1000 / Math.Sqrt(2), v, 9));
    }

    [Fact]
    public void ObliqueCoupling()
    {
        var r = Solve(Create([new("1", default, Pin), new("2", new(0, 0, 2), Pin), new("3", new(2, 0, 0), Restraint.U2, new(0, 0, -5000))],
            [new("B1", "1", "3", Area, E), new("B2", "3", "2", Area, E)]));
        Assert.Equal(-5000, Forces(r)[0], 8);
        Assert.Equal(5000 * Math.Sqrt(2), Forces(r)[1], 8);
    }

    // A propped cantilever beam and a bar hung from its tip share one document. Compatibility: F = P k2 / (k1 + k2).
    [Fact]
    public void BarAndBeamShareOneModel()
    {
        var bars = Create([new("1", new(3, 0, 4), Pin), new("2", new(3, 0, 2), default, new(0, 0, -50000)), new("3", new(0, 0, 2), Restraint.Fixed)],
            [new("Hanger", "1", "2", Area, E)]);
        var d = bars.Definitions;
        var beam = new RectangleSection(new("Beam"), d.Materials[0].Id, 0.2, 0.4);
        var points = bars.Points.ToDictionary(p => p.Label);
        var model = bars with
        {
            Definitions = d with { FrameSections = d.FrameSections.Add(beam) },
            Frames = bars.Frames.Add(new(ObjectId.New(), "Beam", points["3"].Story, points["3"].Id, points["2"].Id, beam.Id))
        };
        var r = Solve(model);
        double inertia = 0.2 * Math.Pow(0.4, 3) / 12;
        double shear = E / 2.6 * (5d / 6) * 0.08;
        double tip = 1 / (27 / (3 * E * inertia) + 3 / shear);
        double hanger = E * Area / 2;
        Assert.Equal(50000 * hanger / (hanger + tip), Forces(r)[0], 5);
        Assert.Equal(-50000 / (hanger + tip), r.U[8], 12);
    }

    [Fact]
    public void Mechanism() => Assert.Throws<ArithmeticException>(() => Solve(Bar(Restraint.Free)));

    [Fact]
    public void Cancellation()
    {
        var building = Meshing.Build(Bar());
        Assert.Throws<OperationCanceledException>(() => new BuildingAnalysis().Solve(building, new AnalysisRequest(), new(true)));
    }

    [Fact]
    public async Task EditsShareHistoryLockAndCases()
    {
        var session = new Session(Example());
        var api = new StructuralModel(session);
        var section = (GeneralSection)session.Document.Definitions.FrameSections.Single();
        session.Execute(new DefineFrameSection(section with { Area = 2 * section.Area }));
        session.Execute(new DefineLoadCase(new("Twice", new(StiffnessSource.Unstressed), [new PatternCaseLoad(new("LOAD"), 2)], new LinearStaticOptions())));
        var output = await api.Analyze.RunCase(new BuildingAnalysis(), "Twice");
        // Twice the load on twice the area moves as the example does.
        Assert.Equal(-120000 * Math.Pow(22, 1.5) / (36 * 4e8), output!.Study.Result.U[26], 12);
        Assert.All(api.Results.FrameForce(session.Document.Frames[0].Id).Stations, s => Assert.Equal(-20000 * Math.Sqrt(22), s.P, 6));
        session.Undo();
        session.Undo();
        Assert.Equal(section, session.Document.Definitions.FrameSections.Single());
        await Assert.ThrowsAsync<KeyNotFoundException>(() => api.Analyze.RunCase(new BuildingAnalysis(), "Twice"));
    }

    [Fact]
    public void SelfWeightOfBarsGoesToTheirJoints()
    {
        var model = Example();
        var material = model.Definitions.Materials.Single() with { WeightDensity = 78500, MassDensity = 78500 / 9.80665 };
        var building = Meshing.Build(model with { Definitions = model.Definitions with { Materials = [material] } });
        var definition = new LoadCaseDefinition("Own", new(StiffnessSource.Unstressed), [new PatternCaseLoad(new("LOAD"), 1)], new LinearStaticOptions());
        var r = CaseFactory.Static(building, definition).Execute(new BuildingAnalysis(), building, default).Response;
        double weight = 4 * Math.Sqrt(22) * Area * 78500;
        Assert.Equal(weight, r.WeightN, 8);
        Assert.Equal(120000 + weight, r.Base[2], 6);
    }

    [Fact]
    public void StoryDriftWithJointWeightIsRejected()
    {
        var building = Meshing.Build(Example());
        Assert.Contains("MS1603", Assert.Throws<InvalidDataException>(() => CaseFactory.Study(building, 0, Tangent.StoryMass)).Message);
    }

    [Fact]
    public void ReleasesOnABarAreRejected()
    {
        var model = Example();
        var released = model.Frames[0] with { Assignments = new(new(new(M3: 0), default)) };
        var error = Assert.Throws<InvalidDataException>(() => Meshing.Build(model with { Frames = model.Frames.SetItem(0, released) }));
        Assert.Contains("MS1203", error.Message);
    }

    [Fact]
    public void FilesKeepTheBehavior()
    {
        var path = Path.ChangeExtension(Path.GetTempFileName(), ".mstructural");
        try
        {
            var model = Example();
            Assert.Equal(3, PhysicalSchema.VersionFor(model));
            NativeBuilding.SavePhysical(path, model);
            Assert.Equal(FrameBehavior.Truss, ModelFiles.Read(path).Definitions.FrameSections.Single().Behavior);
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Save(path, Meshing.Build(model)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EtabsTextReleasesTheEndsOfBars()
    {
        var export = E2kExporter.Export(Example());
        Assert.Equal(4, export.Text.Split('\n').Count(line => line.Contains("LINEASSIGN") && line.Contains("RELEASE") &&
            line.Contains("M2I") && line.Contains("M3I") && line.Contains("M2J") && line.Contains("M3J") && line.Contains("TI")));
        // Read back as released frames, the structure answers as the truss does.
        var copy = E2kImporter.Import(export.Text.Split('\n')).Model;
        Assert.All(copy.Frames, f => Assert.Equal(EndReleases.Truss, f.Assignments!.Releases));
    }

    [Fact]
    public void OldProjectsOpenAndDamageIsFound()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Pyramid.mstruct");
        var model = ModelFiles.Read(source);
        Assert.Equal(4, model.Frames.Length);
        Assert.Equal(Solve(Example()).U.ToArray(), Solve(model).U.ToArray());
        var damaged = Path.ChangeExtension(Path.GetTempFileName(), ".mstruct");
        try
        {
            File.WriteAllText(damaged, File.ReadAllText(source).Replace("120000", "120001"));
            Assert.Throws<InvalidDataException>(() => ModelFiles.Read(damaged));
        }
        finally
        {
            File.Delete(damaged);
        }
    }
}
