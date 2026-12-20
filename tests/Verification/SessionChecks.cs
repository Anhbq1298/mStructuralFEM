using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

public sealed class SessionChecks
{
    private static PhysicalModel Demo() =>
        BuildingText.ParsePhysical(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));

    [Fact]
    public void ObserversSeeOnlyCommittedBatchesAndHistoryMoves()
    {
        var initial = Demo();
        var api = new StructuralModel(new Session(initial));
        var revisions = new List<PhysicalModel>();
        api.ModelChanged += revisions.Add;
        var frame = initial.Frames.First();
        var edit = new AssignModifiers(frame.Id, new(Axial: 0.5));
        api.Execute([edit, new AssignReleases(frame.Id, true)]);
        var changed = api.Snapshot;
        Assert.Throws<InvalidDataException>(() => api.Execute([edit, new AssignSection(frame.Id, new("missing"))]));
        api.Undo();
        api.Undo();
        api.Redo();
        Assert.Equal(new[] { changed, initial, changed }, revisions);
    }

    [Fact]
    public void AreaAssignmentsFlowFromApiThroughCommandsToMesh()
    {
        var initial = Demo();
        var api = new StructuralModel(new Session(initial));
        var area = initial.Areas.First();
        api.AreaObj.SetModifiers(area.Id, 0.63, 0.74);
        var assigned = api.AreaObj.GetAssignments(area.Id);
        Assert.Equal(0.63, assigned.MembraneScale);
        Assert.Equal(0.74, assigned.BendingScale);
        var mesh = Meshing.Build(api.Snapshot);
        var owner = mesh.Members.Single(m => m.Label == area.Label && m.Story == area.Story.Value);
        Assert.NotEmpty(owner.ElementIndices);
        Assert.All(owner.ElementIndices, index => Assert.Equal(0.63, mesh.Panels[index].MembraneScale));
        Assert.Throws<InvalidDataException>(() => api.AreaObj.SetModifiers(area.Id, -1, 1));
        api.Undo();
        Assert.Same(initial, api.Snapshot);
    }

    [Fact]
    public void ApiSharesTheEditorRevisionAndHistory()
    {
        var original = Demo();
        var session = new Session(original);
        var api = new StructuralModel(session);
        var frame = original.Frames.First();
        var other = original.Definitions.FrameSections.First(section => section.Id != frame.Section);
        Assert.Equal((frame.I, frame.J), api.FrameObj.GetPoints(frame.Id));
        Assert.Contains(frame.I, api.PointObj.GetIds());
        Assert.Throws<KeyNotFoundException>(() => api.PointObj.Get(frame.Id));
        var area = original.Areas.First();
        Assert.Equal(area.Corners, api.AreaObj.GetPoints(area.Id));
        Assert.Equal(area.Section, api.AreaObj.GetProperty(area.Id));
        Assert.Throws<InvalidDataException>(() => api.AreaObj.SetProperty(area.Id, new("missing")));
        var point = api.PointObj.Get(frame.I);
        Assert.Throws<OperationCanceledException>(() =>
            api.PointObj.SetPosition(point.Id, point.Position, new CancellationToken(true)));
        Assert.Same(original, api.Snapshot);
        Assert.False(session.History.CanUndo);
        api.FrameObj.SetSection(frame.Id, other.Id);
        Assert.Same(session.Document, api.Snapshot);
        Assert.Equal(other.Id, api.FrameObj.GetSection(frame.Id));
        api.Undo();
        Assert.Same(original, api.Snapshot);
        Assert.Throws<InvalidDataException>(() => api.Execute([new AssignSection(frame.Id, other.Id),
            new AssignSection(frame.Id, new("missing"))]));
        Assert.Same(original, api.Snapshot);
        api.Redo();
        Assert.Equal(other.Id, api.FrameObj.GetSection(frame.Id));
    }

    [Fact]
    public void AtomicAssignmentsPreserveIdentityAndRollbackInvalidBatch()
    {
        var original = Demo();
        var session = new Session(original);
        var frame = original.Frames.First();
        var other = original.Definitions.FrameSections.Single(section => section.Id != frame.Section);
        session.Execute([new AssignSection(frame.Id, other.Id), new AssignReleases(frame.Id, true),
            new AssignModifiers(frame.Id, new(Axial: 0.75)), new AssignRole(frame.Id, FrameRole.Brace)]);
        var after = session.Document;
        Assert.NotEqual(original.Version, after.Version);
        var changed = after.Frames.First();
        Assert.Equal(frame.Id, changed.Id);
        Assert.Equal(other.Id, changed.Section);
        Assert.Equal(FrameRole.Brace, changed.RoleOverride);
        Assert.True(changed.Factors!.ReleaseI);
        Assert.Equal(0.75, changed.Factors.Axial);
        session.Undo();
        Assert.Same(original, session.Document);
        Assert.False(session.History.CanUndo);
        Assert.Throws<InvalidDataException>(() => session.Execute([new AssignReleases(frame.Id, true),
            new AssignSection(frame.Id, new("missing"))]));
        Assert.Same(original, session.Document);
        Assert.True(session.History.CanRedo);
        session.Redo();
        Assert.Same(after, session.Document);
        session.Undo();
        session.Execute(new AssignModifiers(frame.Id, new(Iz: 0.5)));
        Assert.False(session.History.CanRedo);
    }

    [Fact]
    public void RegistryRejectsUnknownCommandsAndCopiesAddressTheNewTarget()
    {
        var registry = new CommandRegistry();
        Assert.Equal(typeof(AssignSection), registry.Resolve(nameof(AssignSection)));
        Assert.Throws<InvalidDataException>(() => registry.Resolve("Missing"));
        var model = Demo();
        var move = new MovePoint(model.Points.First().Id, new(5, 6, 7));
        var copy = move with { Point = model.Points.Last().Id };
        Assert.Equal(copy.Point, copy.Target);
        var session = new Session(model, registry);
        Assert.Throws<OperationCanceledException>(() => session.Execute(move, new CancellationToken(true)));
        Assert.False(session.History.CanUndo);
        Assert.Same(model, session.Document);
    }

    [Fact]
    public void DrawDeleteAndMoveValidateTopology()
    {
        var original = Demo();
        var session = new Session(original);
        var point = new PointObject(ObjectId.New(), "Extra", new("Base"), new(7, 0, 0));
        session.Execute(new AddPoint(point));
        session.Execute(new MovePoint(point.Id, new(8, 0, 0), Restraint.Fixed));
        Assert.Equal(8, session.Document.Points.Last().Position.X);
        var frame = new FrameObject(ObjectId.New(), "D9", point.Story, original.Points.First().Id, point.Id,
            original.Frames.First().Section);
        session.Execute(new DrawFrame(frame));
        var before = session.Document;
        Assert.False(new DeletePoint(point.Id).Validate(before).IsValid);
        Assert.Throws<InvalidDataException>(() => session.Execute(new DeletePoint(point.Id)));
        Assert.Throws<InvalidDataException>(() => session.Execute(new DrawFrame(frame with { Id = ObjectId.New(), Label = "D10" })));
        Assert.Same(before, session.Document);
        session.Execute(new DeleteMember(frame.Id));
        session.Execute(new DeletePoint(point.Id));
        Assert.Equal(original.Points.ToArray(), session.Document.Points.ToArray());
    }

    [Fact]
    public void AreasResolveDefinitionsById()
    {
        var model = Demo();
        var wall = model.Areas.First();
        Assert.Equal(AreaRole.Wall, wall.Role);
        var slab = new SlabSection(new("S"), model.Definitions.Materials.First().Id, 0.16);
        var another = slab with { Id = new("T"), Thickness = 0.25 };
        var session = new Session(model with
        {
            Areas = [],
            Definitions = model.Definitions with { ShellSections = [.. model.Definitions.ShellSections, slab, another] }
        });
        session.Execute(new DrawWall(wall));
        var floor = AreaObject.Floor(ObjectId.New(), "F1", new("L1"),
            [.. model.Points.Where(p => p.Story.Value == "L1").OrderBy(p => p.Label).Select(p => p.Id)], slab.Id);
        session.Execute(new DrawFloor(floor));
        session.Execute([new AssignShellSection(floor.Id, another.Id), new AssignShellModifiers(floor.Id, 0.9, 0.6)]);
        var mesh = Meshing.Build(session.Document);
        Assert.Equal(4, mesh.Panels.Length);
        Assert.Equal(0.25, mesh.Panels.Last().Thickness);
        Assert.Equal(0.6, mesh.Panels.Last().Bending);
        Assert.Throws<InvalidDataException>(() => session.Execute(new AssignShellSection(wall.Id, slab.Id)));
    }

    [Fact]
    public async Task EditingInvalidatesOutputAndRejectsLateSolveEvenAfterUndo()
    {
        var session = new Session(Demo());
        var completed = await session.AnalyzeAsync(new BuildingAnalysis(), 0, false);
        Assert.Equal(session.Document.Version, completed!.Version);
        var edit = new AssignReleases(session.Document.Frames.First().Id, true);
        session.Execute(edit);
        Assert.Null(session.Output);
        session.Undo();
        var solver = new BlockedSolver();
        var pending = session.AnalyzeAsync(solver, 0, false);
        await solver.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        session.Execute(edit);
        session.Undo();
        solver.Finish.SetResult();
        Assert.Null(await pending);
        Assert.Null(session.Output);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            session.AnalyzeAsync(new BuildingAnalysis(), 0, false, new CancellationToken(true)));
    }

    private sealed class BlockedSolver : IBuildingSolver
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finish { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default)
        {
            Started.SetResult();
            Finish.Task.WaitAsync(TimeSpan.FromSeconds(10), token).GetAwaiter().GetResult();
            return new BuildingAnalysis().Solve(building, request, token);
        }
    }
}
