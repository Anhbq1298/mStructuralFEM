using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Text.Json;
using Xunit;

namespace Verification;

public sealed class DefinitionChecks
{
    private static PhysicalModel Stored() => NativeBuilding.ReadPhysical(
        Path.Combine(AppContext.BaseDirectory, "PhysicalV2", "Assigned.mstructural"));

    private static PhysicalModel Demo() =>
        BuildingText.ParsePhysical(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));

    private static double Weight(PhysicalModel model) => new BuildingAnalysis().Solve(Meshing.Build(model), 0).WeightN;

    [Fact]
    public void RenamingEveryKindKeepsReferencesAndUndoes()
    {
        var session = new Session(Stored());
        session.Execute([new DefineDiaphragm(new("D1")), new DefineGroup(new("Core", "#112233")),
            new DefineGridSystem(new("G1", 0, 0, 0, [new("A", GridAxis.X, 0), new("1", GridAxis.Y, 0)])),
            new DefineLinkProperty(new("K1", U1: 1e6))]);
        Assert.Equal(["Columns", "Core", "North", "Slabs"], session.Document.Definitions.Groups.Select(g => g.Name));
        var before = session.Document;
        (DefinitionKind, string)[] renames = [(DefinitionKind.Material, "Concrete"), (DefinitionKind.FrameSection, "C400x400"),
            (DefinitionKind.ShellSection, "Wall 200"), (DefinitionKind.Diaphragm, "D1"), (DefinitionKind.Group, "Core"),
            (DefinitionKind.Story, "L01"), (DefinitionKind.LoadPattern, "DEAD"), (DefinitionKind.GridSystem, "G1"),
            (DefinitionKind.LinkProperty, "K1")];
        foreach (var (kind, name) in renames)
        {
            int uses = DefinitionUsage.Find(session.Document, kind, name).Length;
            session.Execute(new RenameDefinition(kind, name, "Renamed"));
            var after = session.Document;
            // No object and no definition changes, only the table of names.
            Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after with { Version = before.Version, Definitions = after.Definitions with { Names = default } }));
            Assert.Equal(uses, DefinitionUsage.Find(after, kind, name).Length);
            var named = after.WithNames();
            Assert.Empty(DefinitionUsage.Find(named, kind, name));
            Assert.Equal(uses, DefinitionUsage.Find(named, kind, "Renamed").Length);
            Assert.Equal(name, after.Definitions.KeyOf(kind, "Renamed"));
            Assert.Null(after.Definitions.KeyOf(kind, name));
            session.Undo();
            Assert.Same(before, session.Document);
        }
        Assert.Throws<InvalidDataException>(() => session.Execute(new RenameDefinition(DefinitionKind.Material, "None", "X")));
    }

    [Fact]
    public void NamesCanBeSwappedReusedAndStored()
    {
        var session = new Session(Stored());
        session.Execute(new DefineFrameSection(new RectangleSection(new("Spare"), new("Concrete"), 0.2, 0.2)));
        const DefinitionKind Section = DefinitionKind.FrameSection;
        Assert.Throws<InvalidDataException>(() => session.Execute(new RenameDefinition(Section, "Spare", "C400x400")));
        session.Execute([new RenameDefinition(Section, "Spare", "T"), new RenameDefinition(Section, "C400x400", "Spare")]);
        // The name "C400x400" is free now although its key is not.
        Assert.Equal("C400x400~2", session.Document.Definitions.NewKey(Section, "C400x400"));
        session.Execute(new RenameDefinition(Section, "Spare", "C400x400"));
        Assert.Equal("Spare", session.Document.Definitions.NameOf(Section, "C400x400"));
        Assert.Equal("Spare", session.Document.Definitions.KeyOf(Section, "C400x400"));
        Assert.Equal("Spare", session.Document.WithNames().Frames[0].Section.Value);
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, session.Document);
            Assert.StartsWith("{\"Version\":3,", File.ReadAllText(path));
            Assert.Equal(JsonSerializer.Serialize(session.Document), JsonSerializer.Serialize(NativeBuilding.ReadPhysical(path)));
        }
        finally
        {
            File.Delete(path);
        }
        session.Execute(new DeleteDefinition(Section, "Spare"));
        Assert.Equal("C400x400", Assert.Single(session.Document.Definitions.Names).Key);
        // Back to the key: the table is empty again and the file needs no new version for it.
        session.Execute(new RenameDefinition(Section, "C400x400", "C400x400"));
        Assert.True(session.Document.Definitions.Names.IsDefault);
    }

    [Fact]
    public void TwoStoriesSwapNamesInOneStep()
    {
        var session = new Session(Demo());
        var stories = session.Document.Definitions.Stories;
        string[] names = [.. stories.Select(s => s.Id.Value)];
        (names[1], names[2]) = (names[2], names[1]);
        session.Execute(new DefineStories(stories, [.. names]));
        Assert.Equal(stories, session.Document.Definitions.Stories);
        Assert.Equal(names, session.Document.WithNames().Definitions.Stories.Select(s => s.Id.Value));
        session.Undo();
        Assert.True(session.Document.Definitions.Names.IsDefault);
    }

    [Fact]
    public void AnalysisAndExportShowNames()
    {
        var model = Demo();
        var section = model.Frames[0].Section.Value;
        var story = model.Frames[0].Story.Value;
        var session = new Session(model);
        session.Execute([new RenameDefinition(DefinitionKind.FrameSection, section, "Shown section"), new RenameDefinition(DefinitionKind.Story, story, "Shown story")]);
        var building = Meshing.Build(session.Document);
        Assert.Contains(building.Members, o => o.Story == "Shown story");
        Assert.DoesNotContain(building.Members, o => o.Story == story);
        // Names change no number.
        Assert.Equal(Weight(model), Weight(session.Document));
        var text = string.Join("\n", E2kExporter.Export(session.Document).Text);
        Assert.Contains("\"Shown section\"", text);
        Assert.DoesNotContain($"\"{section}\"", text);
        Assert.DoesNotContain($"\"{story}\"", text);
    }

    [Fact]
    public void UsedDefinitionsCannotBeDeleted()
    {
        var session = new Session(Stored());
        var error = Assert.Throws<InvalidDataException>(() =>
            session.Execute(new DeleteDefinition(DefinitionKind.FrameSection, "C400x400")));
        Assert.Contains("used by 4", error.Message);
        session.Execute(new DefineFrameSection(new RectangleSection(new("Spare"), new("Concrete"), 0.2, 0.2) { Color = "#A0B1C2" }));
        session.Execute(new DeleteDefinition(DefinitionKind.FrameSection, "Spare"));
        Assert.DoesNotContain(session.Document.Definitions.FrameSections, s => s.Id.Value == "Spare");
    }

    [Fact]
    public void StoryEditMovesItsPointsAndKeepsTheirOffsets()
    {
        var session = new Session(Stored());
        var stories = session.Document.Definitions.Stories;
        session.Execute(new DefineStories([stories[0], stories[1] with { Elevation = 4, Height = 4 },
            stories[2] with { Elevation = 7 }]));
        Assert.All(session.Document.Points.Where(p => p.Story.Value == "L01"), p => Assert.Equal(4, p.Position.Z));
        Assert.All(session.Document.Points.Where(p => p.Story.Value == "Base"), p => Assert.Equal(0, p.Position.Z));
    }

    [Fact]
    public void SectionAndObjectFactorsMultiplyOnce()
    {
        var model = Demo();
        var d = model.Definitions;
        double full = Weight(model);
        var half = model with { Definitions = d with
        {
            FrameSections = [.. d.FrameSections.Select(s => s with { Modifiers = new(Weight: 0.5) })],
            ShellSections = [.. d.ShellSections.Select(s => s with { Modifiers = new(Weight: 0.5) })]
        } };
        Assert.Equal(full / 2, Weight(half), full * 1e-12);
        var quarter = half with
        {
            Frames = [.. half.Frames.Select(f => f with { WeightModifier = 0.5 })],
            Areas = [.. half.Areas.Select(a => a with { Modifiers = a.Modifiers with { Weight = 0.5 } })]
        };
        Assert.Equal(full / 4, Weight(quarter), full * 1e-12);
        Assert.Equal(new BuildingAnalysis().Solve(Meshing.Build(model), 0).MassKg.Sum(),
            new BuildingAnalysis().Solve(Meshing.Build(quarter), 0).MassKg.Sum(), 1e-8);
        var stiff = model with { Definitions = d with {
            FrameSections = [.. d.FrameSections.Select(s => s with { Modifiers = new(Area: 0.8, I33: 0.5) })] },
            Frames = [.. model.Frames.Select(f => f with { Factors = new(Axial: 0.5, Iz: 0.5) })] };
        Assert.All(Meshing.Build(stiff).Frames, f => Assert.Equal((0.4, 0.25), (f.Factors!.Axial, f.Factors.Iz)));
    }

    [Fact]
    public void UnsupportedDataSavesButCannotBeAnalysed()
    {
        var model = Stored();
        var wall = model.Areas[1];
        var session = new Session(model);
        var top = model.Points.Last();
        session.Execute([new AssignPointSprings(top.Id, new(KZ: 2e7)), new AssignPointMass(top.Id, new(MX: 100, MY: 100)),
            new AssignAreaModifiers(wall.Id, new(F11: 0.7, F22: 0.35)), new AssignAreaAxes(wall.Id, 30),
            new DefineDiaphragm(new("D1", DiaphragmRigidity.SemiRigid)), new AssignGroups(top.Id, ["Core"]),
            new AssignPointRestraints(top.Id, Restraint.U3), new DrawOpening(AreaObject.Opening(ObjectId.New(), "O1",
                new("L01"), [.. model.Points.Skip(4).Take(3).Select(p => p.Id)]))]);
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, session.Document);
            var reopened = NativeBuilding.ReadPhysical(path);
            Assert.Equal(SnapshotEncoding.PhysicalDigest(session.Document), SnapshotEncoding.PhysicalDigest(reopened));
            Assert.Equal(new ShellModifiers(F11: 0.7, F22: 0.35), reopened.Areas[1].Modifiers);
            Assert.Equal(AreaRole.Opening, reopened.Areas[3].Role);
            Assert.Equal(2e7, reopened.Points.Last().Springs!.KZ);
            var error = Assert.Throws<InvalidDataException>(() => Meshing.Build(reopened));
            foreach (var text in new[] { "springs", "joint mass", "Directional", "Rotated", "Semi-rigid", "Openings" })
            {
                Assert.Contains(text, error.Message);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RotatedGridMapsToGlobalCoordinates()
    {
        var p = new GridSystem("G", 10, 20, 90, []).ToGlobal(3, 4);
        Assert.Equal(6, p.X, 1e-12);
        Assert.Equal(23, p.Y, 1e-12);
    }
}
