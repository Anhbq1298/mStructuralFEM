using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Xunit;

namespace Verification;

public sealed class ModellingHelperChecks
{
    private static readonly StoryId L1 = new("L01");

    // One asymmetric bay. Oblong columns and an eccentric beam make any axis error change the periods.
    private static PhysicalModel Bay()
    {
        var model = BuildingTemplate.Create([6], [4], 1, 3);
        var d = model.Definitions;
        var oblong = new RectangleSection(new("C300x700"), new("Concrete"), 0.3, 0.7);
        return model with
        {
            Definitions = d with { FrameSections = d.FrameSections.Add(oblong), Grids = default },
            Frames = [.. model.Frames.Select(f => f.Label switch
            {
                "C1" => f with { Section = oblong.Id },
                "C2" => f with { Section = oblong.Id, Factors = new(Angle: 0.3) },
                "B1" => f with { Factors = new(Angle: 0.2), Assignments = new(new(new(M3: 0)), new(0.2, 0, 1), 7) },
                _ => f
            })]
        };
    }

    private static double[] Periods(PhysicalModel model, int modes = 3) =>
        [.. new BuildingAnalysis().Solve(Meshing.Build(model), modes).Modes.Select(m => m.Period)];

    private static void Close(double[] expected, double[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        foreach (var (a, b) in expected.Zip(actual)) Assert.Equal(a, b, a * 1e-7);
    }

    private static ImmutableArray<ObjectId> All(PhysicalModel m) => [.. m.Objects().Select(o => o.Id)];

    private static PhysicalModel Run(PhysicalModel model, IModelCommand command)
    {
        var session = new Session(model);
        session.Execute(command);
        var result = session.Document;
        session.Undo();
        Assert.Same(model, session.Document);
        return result;
    }

    private static PhysicalModel Only(PhysicalModel after, PhysicalModel before)
    {
        var old = All(before).ToHashSet();
        return after with
        {
            Points = after.Points.RemoveAll(p => old.Contains(p.Id)),
            Frames = after.Frames.RemoveAll(f => old.Contains(f.Id)),
            Areas = after.Areas.RemoveAll(a => old.Contains(a.Id))
        };
    }

    public static TheoryData<string> Moves => ["shift", "turn 90", "turn 37", "mirror x", "mirror 25"];

    [Theory]
    [MemberData(nameof(Moves))]
    public void ACopyRespondsLikeItsOriginal(string move)
    {
        var model = Bay();
        var ids = All(model);
        var line = new V3(Math.Cos(25 * Math.PI / 180), Math.Sin(25 * Math.PI / 180), 0);
        ReplicateCommand command = move switch
        {
            "shift" => new ReplicateLinear(ids, new(10, 2, 0), 1),
            "turn 90" => new ReplicateRadial(ids, new(-5, -5, 0), 90, 1),
            "turn 37" => new ReplicateRadial(ids, new(-9, -9, 0), 37, 1),
            "mirror x" => new ReplicateMirror(ids, new(0, -2, 0), new(1, -2, 0)),
            _ => new ReplicateMirror(ids, new(0, -9, 0), new V3(0, -9, 0) + line)
        };
        var both = Run(model, command);
        Assert.Equal(0, command.Skipped(model, both));
        var copy = Only(both, model);
        Assert.Equal((model.Points.Length, model.Frames.Length, model.Areas.Length), (copy.Points.Length, copy.Frames.Length, copy.Areas.Length));
        Close(Periods(model), Periods(copy));
    }

    [Fact]
    public void CopiesKeepExistingObjectsAndCountSkips()
    {
        var model = BuildingTemplate.Create([6], [4], 1, 3);
        var command = new ReplicateLinear(All(model), new(6, 0, 0), 2);
        var after = Run(model, command);
        // Each copy shares a line of 2 columns, 1 beam and 4 joints with its neighbour.
        Assert.Equal((4 + 2 * 2, 4 + 2 * 3, 3), (after.Frames.Count(f => f.Label[0] == 'C'), after.Frames.Count(f => f.Label[0] == 'B'), after.Areas.Length));
        Assert.Equal(14, command.Skipped(model, after));
        Assert.Equal(model.Frames.ToArray(), after.Frames.Take(model.Frames.Length));
        var regular = BuildingTemplate.Create([6, 6, 6], [4], 1, 3);
        Close(Periods(regular), Periods(after));
        Assert.Contains("existing object", Assert.Throws<InvalidDataException>(() =>
            new Session(after).Execute(new ReplicateLinear([after.Areas[0].Id], new(6, 0, 0), 1))).Message);
    }

    [Fact]
    public void AssignmentsCopyOnlyWhenAsked()
    {
        var model = Bay();
        var beam = model.Frames.Single(f => f.Label == "B1");
        FrameObject Copy(bool assignments)
        {
            var after = Run(model, new ReplicateLinear([beam.Id], new(0, 20, 0), 1, assignments));
            return after.Frames[^1];
        }
        Assert.Equal(beam.Assignments, Copy(true).Assignments);
        Assert.Null(Copy(false).Assignments);
        Assert.Equal(0.2, Copy(false).Factors!.Angle);
        var roller = model.Points[0] with { Restraints = Restraint.U1 | Restraint.U3 };
        var partial = model with { Points = model.Points.Replace(model.Points[0], roller) };
        Assert.Contains("cannot be turned", Assert.Throws<InvalidDataException>(() =>
            new Session(partial).Execute(new ReplicateRadial([roller.Id], new(50, 50, 0), 45, 1))).Message);
    }

    [Fact]
    public void StoriesOfDifferentHeightTakeCopiesAndTheirOwnDiaphragm()
    {
        var model = BuildingTemplate.Create([6], [4], 1, 3);
        model = model with { Areas = [.. model.Areas.Select(a => a with { Diaphragm = "D1" })] };
        var stories = model.Definitions.Stories.Add(new(new("L02"), 7, 4)).Add(new(new("L03"), 10.5, 3.5));
        model = model with { Definitions = model.Definitions with { Stories = stories } };
        ImmutableArray<ObjectId> members = [.. model.Frames.Select(f => f.Id), .. model.Areas.Select(a => a.Id)];
        var tower = Run(model, new ReplicateToStories(members, [new("L02"), new("L03")]));
        Assert.Equal((16, 24, 3), (tower.Points.Length, tower.Frames.Length, tower.Areas.Length));
        Assert.Equal([3d, 7, 10.5], tower.Areas.Select(a => tower.Points.Single(p => p.Id == a.Corners[0]).Position.Z));
        Assert.Equal(3, tower.Frames.Count(f => f.Label == "C1"));
        // One name on three floors acts as three separate rigid floors.
        var named = tower with { Areas = [.. tower.Areas.Select((a, i) => a with { Diaphragm = $"D{i + 1}" })] };
        Close(Periods(named, 6), Periods(tower, 6));
        Assert.True(Periods(tower)[0] < Periods(tower with { Areas = [.. tower.Areas.Select(a => a with { Diaphragm = null })] })[0]);
        Assert.Equal(["L03", "L02", "L01"], ObjectStack.Below(tower, tower.Frames.Last(f => f.Label == "C1").Id)
            .Select(id => tower.Frames.Single(f => f.Id == id).Story.Value));
        Assert.Equal(3, ObjectStack.Below(tower, tower.Areas[2].Id).Length);
        Assert.Equal(2, ObjectStack.Below(tower, tower.Areas[1].Id).Length);
        Assert.Throws<InvalidDataException>(() => new Session(model).Execute(new ReplicateToStories(members, [new("Base")])));
    }

    [Fact]
    public void SimilarStoriesFindTheSameMemberOnEachFloor()
    {
        var model = BuildingTemplate.Create([6, 5], [4], 3, 3);
        model = model with
        {
            Definitions = model.Definitions with
            {
                Stories = [.. model.Definitions.Stories.Select(s => s.Id.Value switch
                {
                    "L01" => s with { IsMaster = true },
                    "L02" => s with { SimilarTo = L1 },
                    _ => s
                })]
            }
        };
        Assert.Equal([L1, new("L02")], SimilarStories.Of(model, new("L02")).ToArray());
        Assert.Equal([new StoryId("L03")], SimilarStories.Of(model, new("L03")).ToArray());
        var beam = model.Frames.Single(f => f.Story == new StoryId("L02") && f.Label == "B2");
        var found = SimilarStories.Counterparts(model, beam.Id);
        Assert.Equal(["L01 B2", "L02 B2"], found.Select(id => model.Frames.Single(f => f.Id == id)).Select(f => $"{f.Story.Value} {f.Label}"));
    }

    [Fact]
    public void TemplateHasTheExpectedCountsAndWeight()
    {
        var model = BuildingTemplate.Create([6, 5], [4, 4, 3], 2, 3.2);
        Assert.Equal((3 * 4 * 3, 2 * (12 + 8 + 9), 2 * 6), (model.Points.Length, model.Frames.Length, model.Areas.Length));
        Assert.Equal(["A", "B", "C", "1", "2", "3", "4"], model.Definitions.Grids[0].Lines.Select(l => l.Label));
        double volume = 2 * (12 * 0.16 * 3.2 + (4 * 11 + 3 * 11) * 0.15 + 11 * 11 * 0.15);
        double weight = new BuildingAnalysis().Solve(Meshing.Build(model), 1).WeightN;
        Assert.Equal(24000 * volume, weight, 24000 * volume * 1e-9);
    }

    [Fact]
    public void RotatedGridTurnsItsColumns()
    {
        PhysicalModel Make(double degrees)
        {
            var model = GridTemplate.Create([6], [4], 1, 3);
            var d = model.Definitions;
            model = model with { Definitions = d with
            {
                Grids = [d.Grids[0] with { RotationDegrees = degrees }],
                FrameSections = d.FrameSections.Add(new RectangleSection(new("Oblong"), new("Concrete"), 0.3, 0.7))
            } };
            model = new DrawOnGrid("G1", L1, GridDrawing.Columns, "Oblong").Apply(model);
            model = new DrawOnGrid("G1", L1, GridDrawing.Beams, "B300x500").Apply(model);
            return model with { Points = [.. model.Points.Select(p => p.Position.Z == 0 ? p with { Restraints = Restraint.Fixed } : p)] };
        }
        Close(Periods(Make(0)), Periods(Make(33)));
        var partial = new DrawOnGrid("G1", L1, GridDrawing.Walls, "Wall 200", (0, 0, 6, 0)).Apply(GridTemplate.Create([6], [4], 1, 3));
        Assert.Single(partial.Areas);
    }

    [Fact]
    public void PointsAndFramesExtrude()
    {
        var model = BlankModel.Create(1);
        var a = new PointObject(ObjectId.New(), "1", new("Base"), new(0, 0, 0));
        var b = new PointObject(ObjectId.New(), "2", new("Base"), new(5, 0, 0));
        model = model with { Points = [a, b] };
        var columns = Run(model, new ExtrudePoints([a.Id, b.Id], new(0, 0, 3), new("C400x400")));
        Assert.Equal(["C1", "C2"], columns.Frames.Select(f => f.Label));
        var beam = Run(model, new ExtrudePoints([a.Id], new(5, 0, 0), new("B300x500")));
        var wall = Run(beam, new ExtrudeFrames([beam.Frames[0].Id], new(0, 0, 3), new("Wall 200")));
        Assert.Equal((AreaRole.Wall, L1), (wall.Areas[0].Role, wall.Areas[0].Story));
        foreach (double y in new[] { 4d, -4 })
        {
            var floor = Run(beam, new ExtrudeFrames([beam.Frames[0].Id], new(0, y, 0), new("Slab 150")));
            var p = floor.Areas[0].Corners.Select(id => floor.Points.Single(x => x.Id == id).Position).ToArray();
            Assert.Equal(20, (p[1] - p[0]).Cross(p[2] - p[0]).Z, 1e-12);
        }
        Assert.Throws<InvalidDataException>(() => new Session(beam).Execute(new ExtrudeFrames([beam.Frames[0].Id], new(0, 1, 1), new("Slab 150"))));
    }
}
