using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Elements;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Interop;
using Structural.Application.Queries;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Core.Numerics;
using Structural.Design.DesignCodes;
using Xunit;
using Xunit.Abstractions;

namespace Verification;

public sealed class PhysicalChecks(ITestOutputHelper log)
{
    private static Building Demo() => BuildingText.Parse(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));

    private static PhysicalModel Beam()
    {
        var input = new Building([new("A", "Base", default, 63), new("B", "Base", new(2, 0, 0))],
            [new("B1", 0, 1, new(30e9, 0.2, 24000), 0.2, 0.2)], []);
        return PhysicalMigration.FromVersionOne(input);
    }

    private static void Close(double expected, double actual, double absolute, double relative)
    {
        Assert.InRange(Math.Abs(expected - actual), 0, absolute + relative * Math.Abs(expected));
    }

    [Fact]
    public void LinksCannotDisappearFromTheAnalyticalModel()
    {
        var model = Beam();
        var frame = model.Frames.Single();
        var link = new LinkObject(ObjectId.New(), "L1", frame.Story, frame.I, frame.J, "Spring");
        var linked = model with { Links = [link] };
        var error = Assert.Single(linked.Validate().Diagnostics, d => d.Code == "MS1203");
        Assert.Equal(link.Id, error.ObjectRef.Id);
        Assert.Contains("MS1203", Assert.Throws<InvalidDataException>(() => Meshing.Build(linked)).Message);
        var invalid = model with { Links = [link with { J = frame.I }] };
        Assert.Contains(invalid.Validate().Diagnostics, d => d.Code == "MS1202");
        Assert.NotEqual(SnapshotEncoding.PhysicalDigest(model), SnapshotEncoding.PhysicalDigest(linked));
    }

    [Fact]
    public void DirectImportKeepsNamedDefinitionsAndUnusedMaterials()
    {
        var lines = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k"))
            .Append("  MATERIAL Spare E 30000 U 0.2 WEIGHTPERVOLUME 0.000024");
        var physical = BuildingText.ParsePhysical(lines);
        Assert.Equal(["C", "Spare"], physical.Definitions.Materials.Select(m => m.Id.Value));
        Assert.Equal("M", physical.Definitions.MassSource.Name);
        Assert.All(physical.Definitions.FrameSections, s => Assert.Equal(new MaterialId("C"), s.Material));
        var result = Meshing.Build(physical);
        var original = Demo();
        Assert.Equal(original.Frames.ToArray(), result.Frames.ToArray());
        Assert.Equal(original.Panels.ToArray(), result.Panels.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MigrateAndCompareEveryReactionAndMode(bool pDelta)
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        string migrated = path + ".v2.mstructural";
        string saved = path + ".copy.mstructural";
        try
        {
            var source = Demo();
            NativeBuilding.Save(path, source);
            var bytes = File.ReadAllBytes(path);
            NativeBuilding.Migrate(path, migrated);
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Migrate(path, migrated));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Migrate(path, path));
            var model = NativeBuilding.ReadPhysical(migrated);
            Assert.Null(model.Imported);
            Assert.Equal(16, model.Points.Length);
            Assert.Equal(24, model.Frames.Length);
            Assert.Equal(3, model.Areas.Length);
            Assert.All(model.Areas, a => Assert.Equal(AreaRole.Wall, a.Role));
            Assert.Equal(2, model.Definitions.FrameSections.Length);
            Assert.Single(model.Definitions.Materials);
            NativeBuilding.SavePhysical(saved, model);
            Assert.Equal(File.ReadAllBytes(migrated), File.ReadAllBytes(saved));
            var solver = new BuildingAnalysis();
            var expected = solver.Solve(source, 6, storyPDelta: pDelta);
            var study = new BuildingStudy(solver).Read(saved, pDelta);
            Assert.Equal(source.Nodes.ToArray(), study.Model.Nodes.ToArray());
            Assert.Equal(source.Frames.ToArray(), study.Model.Frames.ToArray());
            Assert.Equal(source.Panels.ToArray(), study.Model.Panels.ToArray());
            // Version 1 holds frame weight at the joints only. Without the spans both solve the same system.
            var actual = solver.Solve(study.Model with { OwnSpans = [] }, 6, storyPDelta: pDelta);
            foreach (var (a, b) in expected.Base.Take(3).Zip(study.Result.Base)) Close(a, b, 1e-6, 1e-9);
            Assert.Equal(expected.Reactions.Length, actual.Reactions.Length);
            foreach (var (a, b) in expected.Reactions.Zip(actual.Reactions))
            {
                Close(a, b, 1e-6, 1e-6);
            }
            Assert.Equal(6, actual.Modes.Length);
            foreach (var mode in expected.Modes)
            {
                var match = Assert.Single(actual.Modes, candidate => candidate.Shape.SequenceEqual(mode.Shape));
                Close(mode.Period, match.Period, 0, 1e-6);
            }
            Assert.Equal(expected.Base.ToArray(), actual.Base.ToArray());
            Assert.Equal(expected.MassKg.ToArray(), actual.MassKg.ToArray());
            File.WriteAllText(saved, File.ReadAllText(saved).Replace("Roof", "Changed"));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Read(saved));
        }
        finally
        {
            File.Delete(path);
            File.Delete(migrated);
            File.Delete(saved);
        }
    }

    [Fact]
    public void SplitFrameRetainsOnePhysicalOwnerAndOrderedSegmentFactors()
    {
        var beam = Meshing.Build(Beam()) with { OwnSpans = [] };
        var original = beam.Frames.Single();
        var member = beam.Members.Single();
        var split = beam with
        {
            Nodes = beam.Nodes.Add(new("mid", "Base", new(1, 0, 0))),
            Frames = [original with { Id = "first", J = 2 },
                original with { Id = "second", I = 2, Factors = new(Iz: 0.5) }],
            Members = [member with { ElementIndices = [0, 1] }]
        };
        var migrated = PhysicalMigration.FromVersionOne(split);
        Assert.Single(migrated.Frames);
        var rebuilt = Meshing.Build(migrated) with { OwnSpans = [] };
        Assert.Equal(split.Frames.ToArray(), rebuilt.Frames.ToArray());
        Assert.Equal(2, Assert.Single(MemberCatalog.Classify(rebuilt)).Elements);
        var solver = new BuildingAnalysis();
        Assert.Equal(solver.Solve(split, 0).U.ToArray(), solver.Solve(rebuilt, 0).U.ToArray());
    }

    [Fact]
    public void MovingPointRecomputesRoleWithoutChangingIdentity()
    {
        var model = Beam();
        var frame = Assert.Single(model.Frames);
        var end = model.Points.Last();
        var moved = model with { Points = model.Points.Replace(end, end with { Position = new(0, 0, 2) }) };
        Assert.Equal(FrameRole.Beam, frame.Role(model.Points.ToDictionary(p => p.Id)));
        Assert.Equal(FrameRole.Column, frame.Role(moved.Points.ToDictionary(p => p.Id)));
        Assert.Equal(frame.Id, Assert.Single(moved.Frames).Id);
        var brace = moved with { Frames = [frame with { RoleOverride = FrameRole.Brace }] };
        Assert.Equal(MemberRole.Brace, Assert.Single(MemberCatalog.Classify(Meshing.Build(brace))).Role);
    }

    [Fact]
    public void RejectBadDefinitionsAndReferencesBeforeAssembly()
    {
        var model = Beam();
        var frame = model.Frames.Single();
        var bad = model with
        {
            Points = model.Points.Add(model.Points.First()),
            Frames = [frame with { J = ObjectId.New() }],
            Definitions = model.Definitions with
            {
                Materials = [model.Definitions.Materials.Single() with { E = -1 }],
                ShellSections = [new WallSection(new("W"), new("Material-1"), 0.2, ShellModelingType.Layered),
                    new DeckSection(new("D"), new("Material-1"), 0.1, Modeling: ShellModelingType.ShellThin)]
            }
        };
        var result = bad.Validate();
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1200");
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1201" && d.ObjectRef.Label == "D");
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1202" && d.ObjectRef.Id == frame.Id);
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1203");
        Assert.Throws<InvalidDataException>(() => Meshing.Build(bad));
        Assert.Throws<OperationCanceledException>(() => Meshing.Build(model, new CancellationToken(true)));
    }

    [Fact]
    public void GeneralCantileverMatchesClosedFormFlexibilities()
    {
        var model = Beam();
        var definition = model.Definitions.FrameSections.Single();
        var general = new GeneralSection(definition.Id, definition.Material, 0.04, 0.03, 0.025, 0.00015, 0.0001, 0.0002);
        var physical = model with { Definitions = model.Definitions with { FrameSections = [general] } };
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        Building mesh;
        try
        {
            NativeBuilding.SavePhysical(path, physical);
            Assert.Equal(general, Assert.Single(NativeBuilding.ReadPhysical(path).Definitions.FrameSections));
            mesh = NativeBuilding.Read(path);
            Assert.Throws<InvalidDataException>(() => NativeBuilding.Save(path, mesh));
        }
        finally
        {
            File.Delete(path);
        }
        var frame = Assert.Single(mesh.Frames);
        var stiffness = Elements.Beam(new(2, 0, 0), frame.Material, frame.Width, frame.Depth, frame.Factors);
        const int dofs = 6;
        var free = new Sparse(dofs);
        for (int row = 0; row < dofs; row++)
        {
            for (int column = row; column < dofs; column++)
            {
                free.Add(row, column, stiffness[dofs + row, dofs + column]);
            }
        }
        var result = free.Factorize().Solve([1000, 250, 500, 300, 0, 0]);
        const double e = 30e9;
        const double g = 12.5e9;
        const double length = 2;
        double[] expected = [
            1000 * length / (e * general.Area),
            250 * (Math.Pow(length, 3) / (3 * e * general.I22) + length / (g * general.As3)),
            500 * (Math.Pow(length, 3) / (3 * e * general.I33) + length / (g * general.As2)),
            300 * length / (g * general.J)
        ];
        foreach (var (target, actual) in expected.Zip(result))
        {
            log.WriteLine($"Expected {target:R}, actual {actual:R}, relative {Math.Abs(actual / target - 1):R}");
            Close(target, actual, 1e-14, 1e-10);
        }
        var study = new Study(mesh, new BuildingAnalysis().Solve(mesh, 0), false);
        Assert.Throws<InvalidDataException>(() => ElasticScreen.Check(study, 1e6));
    }

    [Fact]
    public void SlabUsesTwoTrianglesAndRejectsInvalidAssignments()
    {
        var beam = Beam();
        var points = beam.Points.Add(new(ObjectId.New(), "C", new("Base"), new(2, 1, 0)))
            .Add(new(ObjectId.New(), "D", new("Base"), new(0, 1, 0)));
        var floor = AreaObject.Floor(ObjectId.New(), "F1", new("Base"), [.. points.Select(p => p.Id)], new("S1"));
        var slab = new SlabSection(floor.Section, beam.Definitions.Materials.Single().Id, 0.15);
        var model = beam with
        {
            Points = points,
            Areas = [floor],
            Definitions = beam.Definitions with { ShellSections = [slab] }
        };
        var mesh = Meshing.Build(model);
        Assert.Equal(2, mesh.Panels.Length);
        Assert.All(mesh.Panels, panel => Assert.Equal(1, panel.Bending));
        Assert.Equal(MemberRole.Floor, MemberCatalog.Classify(mesh).Last().Role);
        var thick = model with { Definitions = model.Definitions with
            { ShellSections = [slab with { Modeling = ShellModelingType.ShellThick }] } };
        Assert.All(Meshing.Build(thick).Panels, panel => Assert.True(panel.Thick));
        foreach (ShellSection unsupported in new ShellSection[] {
            slab with { Modeling = ShellModelingType.Membrane },
            slab with { Modeling = ShellModelingType.Layered },
            new WallSection(slab.Id, slab.Material, slab.Thickness) })
        {
            var invalid = model with { Definitions = model.Definitions with { ShellSections = [unsupported] } };
            Assert.Throws<InvalidDataException>(() => Meshing.Build(invalid));
        }
    }

    [Fact]
    public void IndependentDensityAndGravitySurvivePreparedMigration()
    {
        var model = Beam();
        var definitions = model.Definitions;
        var modified = model with
        {
            Definitions = definitions with
            {
                Materials = [definitions.Materials.Single() with { MassDensity = 2000 }],
                LoadPatterns = [definitions.LoadPatterns.Single() with { SelfWeightMultiplier = 0.5 }]
            }
        };
        var mesh = Meshing.Build(modified) with { OwnSpans = [] };
        var result = new BuildingAnalysis().Solve(mesh, 0);
        Close(160, result.MassKg.Sum(), 1e-10, 1e-12);
        Close(960, result.WeightN, 1e-10, 1e-12);
        log.WriteLine($"Mass {result.MassKg.Sum():R}, weight {result.WeightN:R}");
        var migrated = PhysicalMigration.FromVersionOne(mesh);
        Assert.NotNull(migrated.Imported);
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, migrated);
            var restored = NativeBuilding.Read(path);
            Assert.Equal(mesh.Input!.Equations.ToArray(), restored.Input!.Equations.ToArray());
            Assert.Equal(result.Reactions.ToArray(), new BuildingAnalysis().Solve(restored, 0).Reactions.ToArray());
            var moved = migrated with { Points = migrated.Points.SetItem(0, migrated.Points[0] with { Position = new(1, 0, 0) }) };
            Assert.Throws<InvalidDataException>(() => Meshing.Build(moved));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
