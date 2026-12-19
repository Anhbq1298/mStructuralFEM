using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Xunit;

namespace Verification;

public sealed class GeometryEditChecks
{
    private static readonly StoryId L1 = new("L01");

    // One bay 6 m by 4 m on fixed columns 3 m high, with a slab.
    private static PhysicalModel Bay()
    {
        var model = BlankModel.Create(1);
        V3[] plan = [new(0, 0, 0), new(6, 0, 0), new(6, 4, 0), new(0, 4, 0)];
        var low = plan.Select((p, i) => new PointObject(ObjectId.New(), $"A{i}", new("Base"), p, Restraint.Fixed)).ToArray();
        var top = plan.Select((p, i) => new PointObject(ObjectId.New(), $"A{i}", L1, p with { Z = 3 })).ToArray();
        var frames = plan.Select((_, i) => new FrameObject(ObjectId.New(), $"C{i + 1}", L1, low[i].Id, top[i].Id, new("C400x400")))
            .Concat(plan.Select((_, i) => new FrameObject(ObjectId.New(), $"B{i + 1}", L1, top[i].Id, top[(i + 1) % 4].Id, new("B300x500"))));
        var slab = AreaObject.Floor(ObjectId.New(), "F1", L1, [.. top.Select(p => p.Id)], new("Slab 150"));
        return model with { Points = [.. low, .. top], Frames = [.. frames], Areas = [slab] };
    }

    private static FrameObject Frame(PhysicalModel m, string label) => m.Frames.Single(f => f.Label == label);
    private static V3 At(PhysicalModel m, ObjectId id) => m.Points.Single(p => p.Id == id).Position;

    private static double Area(PhysicalModel m, AreaObject a)
    {
        var p = a.Corners.Select(id => At(m, id)).ToArray();
        var sum = new V3(0, 0, 0);
        for (int i = 2; i < p.Length; i++) sum += (p[i - 1] - p[0]).Cross(p[i] - p[0]);
        return sum.Length() / 2;
    }

    // Applies an edit, checks undo, redo, repeatability, file round trip and returns the new model.
    private static PhysicalModel Edit(PhysicalModel model, params ImmutableArray<IModelCommand> commands)
    {
        var session = new Session(model);
        session.Execute(commands);
        var changed = session.Document;
        session.Undo();
        Assert.Same(model, session.Document);
        session.Redo();
        Assert.Same(changed, session.Document);
        var again = new Session(model);
        again.Execute(commands);
        static string Text(PhysicalModel m) => System.Text.Json.JsonSerializer.Serialize(m with { Version = default });
        Assert.Equal(Text(changed), Text(again.Document));
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, changed);
            Assert.Equal(Text(changed), Text(NativeBuilding.ReadPhysical(path)));
        }
        finally
        {
            File.Delete(path);
        }
        return changed;
    }

    private static void Rejected(PhysicalModel model, IModelCommand command, string reason)
    {
        var error = Assert.Throws<InvalidDataException>(() => new Session(model).Execute(command));
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void DividingKeepsEndsAssignmentsAndWeight()
    {
        var model = Bay();
        var beam = Frame(model, "B1") with
        {
            Assignments = new(new(new(M3: 0), new(M2: 5e6)), new(0.2, 0.3, 0.5), 8, new(5)),
            MassModifier = 0.5
        };
        model = model with { Frames = model.Frames.Replace(Frame(model, "B1"), beam) };
        var divided = Edit(model, new DivideFrame(beam.Id, 3));
        var parts = divided.Frames.Where(f => At(divided, f.I).Y == 0 && At(divided, f.J).Y == 0 && At(divided, f.I).Z == 3 && At(divided, f.J).Z == 3)
            .OrderBy(f => At(divided, f.I).X).ToArray();
        Assert.Equal([0d, 2, 4], parts.Select(f => At(divided, f.I).X));
        Assert.Equal(["B1", "B5", "B6"], parts.Select(f => f.Label));
        Assert.Equal(beam.Id, parts[0].Id);
        Assert.Equal(new EndReleases(new(M3: 0)), parts[0].Assignments!.Releases);
        Assert.Equal(default, parts[1].Assignments!.Releases);
        Assert.Equal(new EndReleases(J: new(M2: 5e6)), parts[2].Assignments!.Releases);
        Assert.Equal((0.2, 0d, 0d, 0.3), (parts[0].Assignments!.Offsets.I, parts[0].Assignments!.Offsets.J,
            parts[2].Assignments!.Offsets.I, parts[2].Assignments!.Offsets.J));
        Assert.All(parts, f => Assert.Equal((8, 0.5), (f.Assignments!.CardinalPoint, f.MassModifier)));
        // Joining the three parts restores the original frame and joints.
        var joined = Edit(divided, new JoinFrames([.. parts.Select(f => f.Id)]));
        Assert.Equal(Frame(model, "B1"), Frame(joined, "B1"));
        Assert.Equal(model.Points.ToArray(), joined.Points.ToArray());
    }

    [Fact]
    public void DividedCantileverMatchesTheClosedFormPeriod()
    {
        // A column with lumped mass approaches the Euler value as it is divided.
        var model = BlankModel.Create(1, 10);
        var (low, top) = (new PointObject(ObjectId.New(), "A", new("Base"), new(0, 0, 0), Restraint.Fixed),
            new PointObject(ObjectId.New(), "A", L1, new(0, 0, 10)));
        var column = new FrameObject(ObjectId.New(), "C1", L1, low.Id, top.Id, new("C400x400"));
        model = model with { Points = [low, top], Frames = [column] };
        var solved = new BuildingAnalysis().Solve(Meshing.Build(Edit(model, new DivideFrame(column.Id, 20))), 2);
        double ei = 30e9 * Math.Pow(0.4, 4) / 12;
        double line = 24000 / 9.80665 * 0.16;
        double euler = 2 * Math.PI / (1.875104069 * 1.875104069) * Math.Sqrt(line * 1e4 / ei);
        Assert.Equal(euler, solved.Modes[0].Period, euler * 0.01);
        Assert.Equal(24000 * 0.16 * 10, solved.WeightN, 1e-6);
    }

    [Fact]
    public void FramesDivideWhereOthersCross()
    {
        var model = Bay();
        var a = new PointObject(ObjectId.New(), "X1", L1, new(3, 0, 3));
        var b = new PointObject(ObjectId.New(), "X2", L1, new(3, 4, 3));
        var inner = new FrameObject(ObjectId.New(), "B9", L1, a.Id, b.Id, new("B300x500"));
        model = model with { Points = [.. model.Points, a, b], Frames = [.. model.Frames, inner], Areas = [] };
        Assert.Equal(2, GeometryCheck.Run(model).Count(i => i.Problem.StartsWith("Point on a frame")));
        var changed = Edit(model, new DivideFrameAtJoints(Frame(model, "B1").Id), new DivideFrameAtJoints(Frame(model, "B3").Id));
        Assert.Empty(GeometryCheck.Run(changed));
        // A diagonal from corner to corner meets the inner beam at its middle, (3, 2).
        var corners = changed.Points.Where(p => p.Story == L1).ToDictionary(p => (p.Position.X, p.Position.Y), p => p.Id);
        var diagonal = new FrameObject(ObjectId.New(), "B20", L1, corners[(0, 0)], corners[(6, 4)], new("B300x500"));
        var crossed = Edit(changed, new DrawFrame(diagonal), new DivideFrameAtJoints(diagonal.Id, true), new DivideFrameAtJoints(inner.Id));
        var middle = Assert.Single(crossed.Points, p => p.Position == new V3(3, 2, 3));
        Assert.Equal(4, crossed.Frames.Count(f => f.I == middle.Id || f.J == middle.Id));
        Rejected(model, new DivideFrameAtJoints(Frame(model, "B2").Id), "Nothing divides");
    }

    [Fact]
    public void ReversingLeavesTheResponseUnchanged()
    {
        var model = Bay();
        var beam = Frame(model, "B1") with
        {
            Factors = new(Iz: 0.6, Angle: 0.4),
            Assignments = new(new(new(M3: 0)), new(0.3, 0.1, 0.5), 7)
        };
        model = model with { Frames = model.Frames.Replace(Frame(model, "B1"), beam) };
        var turned = Edit(model, new ReverseFrame(beam.Id));
        Assert.Equal(9, Frame(turned, "B1").Assignments!.CardinalPoint);
        var (a, b) = (new BuildingAnalysis().Solve(Meshing.Build(model), 3), new BuildingAnalysis().Solve(Meshing.Build(turned), 3));
        foreach (var (x, y) in a.Modes.Zip(b.Modes)) Assert.Equal(x.Period, y.Period, x.Period * 1e-8);
        Assert.Equal(a.WeightN, b.WeightN, a.WeightN * 1e-12);
        Assert.Equal(beam, Frame(Edit(turned, new ReverseFrame(beam.Id)), "B1"));
    }

    [Fact]
    public void EndsExtendAndTrim()
    {
        var model = Bay() with { Areas = [] };
        var beam = Frame(model, "B1");
        var longer = Edit(model, new ExtendFrame(beam.Id, true, 1.5));
        Assert.Equal(new V3(7.5, 0, 3), At(longer, Frame(longer, "B1").J));
        Assert.Equal(model.Points.Length + 1, longer.Points.Length);
        var back = Edit(longer, new ExtendFrameTo(beam.Id, true, Frame(model, "B2").Id));
        Assert.Equal(beam, Frame(back, "B1"));
        Assert.Equal(model.Points.Length, back.Points.Length);
        Rejected(model, new ExtendFrame(beam.Id, true, -6), "positive length");
        Rejected(model, new ExtendFrameTo(beam.Id, true, Frame(model, "B3").Id), "do not meet");
    }

    [Fact]
    public void JoiningRejectsAKinkOrABusyJoint()
    {
        var model = Bay();
        Rejected(model, new JoinFrames([Frame(model, "B1").Id, Frame(model, "B2").Id]), "not in line");
        var divided = Edit(model, new DivideFrame(Frame(model, "B1").Id, 2));
        var middle = divided.Points.Single(p => p.Position == new V3(3, 0, 3));
        divided = Edit(divided, new AssignPointRestraints(middle.Id, Restraint.U3));
        Rejected(divided, new JoinFrames([Frame(divided, "B1").Id, Frame(divided, "B5").Id]), "carries other objects");
    }

    [Fact]
    public void PointsMergeAndAlign()
    {
        var model = Bay() with { Areas = [] };
        var stray = new PointObject(ObjectId.New(), "Z", L1, new(6.004, 0, 3));
        var tip = new PointObject(ObjectId.New(), "T", L1, new(8, 1, 3));
        var arm = new FrameObject(ObjectId.New(), "B9", L1, stray.Id, tip.Id, new("B300x500"));
        model = model with { Points = [.. model.Points, stray, tip], Frames = [.. model.Frames, arm] };
        Assert.Single(GeometryCheck.Run(model, 0.01), i => i.Problem.StartsWith("Points closer"));
        var keep = model.Points.Single(p => p.Story == L1 && p.Position == new V3(6, 0, 3));
        var merged = Edit(model, new MergePoints(keep.Id, 0.01));
        Assert.Equal(keep.Id, Frame(merged, "B9").I);
        Assert.DoesNotContain(merged.Points, p => p.Id == stray.Id);
        Rejected(model, new MergePoints(keep.Id, 0.001), "within the tolerance");
        Assert.Equal(new V3(8, 0, 3), At(Edit(merged, new AlignPointsToCoordinate([tip.Id], GridAxis.Y, 0)), tip.Id));
        var onLine = At(Edit(merged, new AlignPoints([tip.Id], new(0, 0, 0), new(1, 1, 0))), tip.Id);
        Assert.Equal(0, (onLine - new V3(4.5, 4.5, 3)).Length(), 1e-12);
        Rejected(merged, new AlignPointsToCoordinate([keep.Id], GridAxis.X, 0), "would coincide");
    }

    [Fact]
    public void AreasDivideSplitAndMerge()
    {
        var model = Bay();
        var slab = model.Areas[0];
        var grid = Edit(model, new DivideArea(slab.Id, 3, 2));
        Assert.Equal(6, grid.Areas.Length);
        Assert.All(grid.Areas, a => Assert.Equal(4, Area(grid, a), 1e-12));
        // 4 by 3 joints, four of them existing corners.
        Assert.Equal(model.Points.Length + 8, grid.Points.Length);
        var split = Edit(model, new SplitArea(slab.Id, new(2, 0, 3), new(3, 4, 3)));
        Assert.Equal([10d, 14], split.Areas.Select(a => Area(split, a)).Order());
        var merged = Edit(split, new MergeAreas(split.Areas[0].Id, split.Areas[1].Id));
        Assert.Equal(24, Area(merged, Assert.Single(merged.Areas)), 1e-12);
        Assert.Equal(model.Points.Length, merged.Points.Length);
        Rejected(model, new SplitArea(slab.Id, new(7, 0, 3), new(7, 4, 3)), "does not cut");
        Rejected(model, new SplitArea(slab.Id, new(2, 0, 0), new(3, 4, 0)), "in the plane");
    }

    [Fact]
    public void CornersAddRemoveAndChamfer()
    {
        var model = Bay();
        var slab = model.Areas[0];
        var triangle = Edit(model, new RemoveAreaVertex(slab.Id, 2));
        Assert.Equal(12, Area(triangle, triangle.Areas[0]), 1e-12);
        Assert.Equal(24, Area(model, Edit(triangle, new AddAreaVertex(slab.Id, 1, new(6, 4, 3))).Areas[0]), 1e-12);
        var cut = Edit(triangle, new ChamferArea(slab.Id, 0, 1, 2));
        Assert.Equal(12 - 1, Area(cut, cut.Areas[0]), 1e-12);
        var five = Edit(model, new ChamferArea(slab.Id, 0, 1, 1));
        Assert.Equal((5, 23.5), (five.Areas[0].Corners.Length, Area(five, five.Areas[0])));
    }

    // Outline of a U: 6 by 4 m with a notch 2 m wide and 3 m deep. Area 24 - 6.
    private static PhysicalModel Notched()
    {
        var model = Bay();
        var id = model.Areas[0].Id;
        int at = Enumerable.Range(0, 4).Single(i =>
        {
            var p = model.Points.Single(x => x.Id == model.Areas[0].Corners[i]).Position;
            var q = model.Points.Single(x => x.Id == model.Areas[0].Corners[(i + 1) % 4]).Position;
            return p.Y == 4 && q.Y == 4;
        });
        return Edit(model, new AddAreaVertex(id, at, new(4, 4, 3)), new AddAreaVertex(id, at + 1, new(4, 1, 3)),
            new AddAreaVertex(id, at + 2, new(2, 1, 3)), new AddAreaVertex(id, at + 3, new(2, 4, 3)));
    }

    [Fact]
    public void ConcaveOutlineSplitsIntoEveryPartAndKeepsItsArea()
    {
        var model = Notched();
        Assert.Equal((8, 18), (model.Areas[0].Corners.Length, Area(model, model.Areas[0])));
        // Across both arms: two arms above and one base below.
        var three = Edit(model, new SplitArea(model.Areas[0].Id, new(0, 2, 3), new(6, 2, 3)));
        Assert.Equal([4d, 4, 10], three.Areas.Select(a => Area(three, a)).Order());
        // Along the bottom of the notch, where the line runs through two corners.
        var level = Edit(model, new SplitArea(model.Areas[0].Id, new(0, 1, 3), new(6, 1, 3)));
        Assert.Equal([6d, 6, 6], level.Areas.Select(a => Area(level, a)).Order());
        // A slanted line through one arm only.
        var arm = Edit(model, new SplitArea(model.Areas[0].Id, new(0, 3, 3), new(1, 4, 3)));
        Assert.Equal([0.5, 17.5], arm.Areas.Select(a => Area(arm, a)).Order());
    }

    [Fact]
    public void ConcaveOutlineSurvivesTextExchangeAndNeedsTheMesh()
    {
        var model = Notched();
        var copy = E2kImporter.Import(E2kExporter.Export(model).Text.Split('\n')).Model;
        Assert.Equal(18, Area(copy, Assert.Single(copy.Areas)), 1e-9);
        var error = Assert.Throws<InvalidDataException>(() => Structural.Analysis.Meshing.Meshing.Build(model));
        Assert.Contains("automatic mesh", error.Message);
    }

    [Theory]
    [InlineData(0, 0, 3, "two corners")]
    [InlineData(7, 2, 3, "crosses")]
    [InlineData(3, 4, 2, "horizontal")]
    public void OutlinesThatCrossOrLeaveThePlaneAreRejected(double x, double y, double z, string reason)
    {
        // The fifth corner follows a corner on the X axis edge.
        V3[] corners = [new(0, 0, 3), new(6, 0, 3), new(6, 4, 3), new(0, 4, 3)];
        corners = reason == "two corners" ? [corners[0], new(x, y, z), .. corners[1..]] : [corners[0], corners[1], corners[2], corners[3], new(x, y, z)];
        Assert.Contains(reason, AreaOutline.Problem(corners, false), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void JointsMoveTogetherAndChangeStory()
    {
        var model = Bay();
        var slab = model.Areas[0];
        // Raising all four corners at once keeps the slab flat. One at a time would not.
        var raised = Edit(model, new MovePoints(slab.Corners, new(0.5, 0, -0.25)));
        Assert.All(slab.Corners, id => Assert.Equal(2.75, raised.Points.Single(p => p.Id == id).Position.Z, 1e-12));
        Assert.Equal(24, Area(raised, raised.Areas[0]), 1e-12);
        Rejected(model, new MovePoints([slab.Corners[0]], new(0, 0, -0.25)), "");
        Rejected(model, new MovePoints([slab.Corners[0]], new(6, 0, 0)), "");
        Rejected(model, new SetCoordinates(slab.Corners, null, null, 50), "above the top story");
        var line = model.Points.Where(p => p.Position is { X: 6, Z: 3 }).Select(p => p.Id).ToImmutableArray();
        var wide = Edit(model, new SetCoordinates(line, 7, null, null));
        Assert.Equal(28, Area(wide, wide.Areas[0]), 1e-12);
    }

    [Fact]
    public void OpeningsStayInsideTheirShellAndApart()
    {
        var model = Notched();
        var id = model.Areas[0].Id;
        var cut = Edit(model, new CutOpening(id, 4.5, 2, 1, 1));
        Assert.Equal((AreaRole.Opening, 1d), (cut.Areas[1].Role, Area(cut, cut.Areas[1])));
        // All four corners lie in the two arms, but the opening would span the notch.
        Rejected(model, new CutOpening(id, 1, 2, 4, 1), "inside the area");
        Rejected(model, new CutOpening(id, 5.5, 2, 1, 1), "inside the area");
        Rejected(cut, new CutOpening(id, 4.2, 2.2, 1, 0.2), "overlaps O1");
        Rejected(cut, new CutOpening(id, 4.5, 2, 1, 1), "overlaps O1");
        Edit(cut, new CutOpening(id, 4.5, 3, 1, 0.5));
    }

    [Fact]
    public void FiltersCombineConditions()
    {
        var model = Bay();
        Assert.Equal(4, new ObjectFilter(Section: "C400x400").Find(model).Length);
        Assert.Equal(13, new ObjectFilter(Story: L1).Find(model).Length);
        var box = (new V3(-1, -1, -1), new V3(1, 1, 4));
        Assert.Equal(["C1"], model.Frames.Where(f => new ObjectFilter(Box: box).Find(model).Contains(f.Id)).Select(f => f.Label));
        Assert.Equal(["C1", "B1", "B4"], model.Frames.Where(f => new ObjectFilter(Box: box, Crossing: true).Find(model).Contains(f.Id)).Select(f => f.Label));
    }

    [Fact]
    public void EditedPlanGeometrySurvivesTheTextRoundTrip()
    {
        var model = Bay();
        var edited = Edit(model, new DivideArea(model.Areas[0].Id, 2, 2), new DivideFrame(Frame(model, "B1").Id, 2));
        var copy = E2kImporter.Import(E2kExporter.Export(edited).Text.Split('\n')).Model;
        static string Shape(PhysicalModel m) => string.Join('\n', m.Frames.Select(f => $"{f.Label} {At(m, f.I)} {At(m, f.J)}")
            .Concat(m.Areas.Select(a => $"{a.Label} {string.Join(' ', a.Corners.Select(c => At(m, c)))}")).Order(StringComparer.Ordinal));
        Assert.Equal(Shape(edited), Shape(copy));
    }
}
