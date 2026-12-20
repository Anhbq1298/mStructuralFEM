using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Application.Files;
using Structural.Application.Results;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Desktop;
using Xunit;

namespace Architecture;

/// <summary>Rules that two screens, or a screen and the API, must share. No window is created here.</summary>
public sealed class EditorRuleChecks : IDisposable
{
    private const double Load = 10000;
    private const double Spring = 2e6;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);
    private readonly string folder = Path.Combine(Path.GetTempPath(), "mStructural-" + Guid.NewGuid().ToString("N"));
    private readonly FakeWindows windows = new();

    public EditorRuleChecks() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, true);

    private async Task<EditorViewModel> Open(PhysicalModel model, IBuildingSolver? solver = null, IRecoveryCopy? recovery = null)
    {
        var editor = EditorFactory.Create(new(new Session(model) { LockAfterAnalysis = true }, "Model", null), solver ?? new BuildingAnalysis(), windows, recovery);
        await editor.Load();
        return editor;
    }

    /// <summary>Two 4 m cantilevers without weight. The first has a vertical spring and 10 kN down at its tip. The second carries nothing.</summary>
    private static PhysicalModel Cantilevers()
    {
        var blank = BlankModel.Create();
        var story = blank.Definitions.Stories.Single(s => s.Id.Value == "L01");
        PointObject Joint(string label, double x, double y) => new(ObjectId.New(), label, story.Id, new(x, y, story.Elevation), x == 0 ? Restraint.Fixed : Restraint.Free);
        PointObject[] p = [Joint("A", 0, 0), Joint("B", 4, 0) with { Springs = new(KZ: Spring) }, Joint("C", 0, 3), Joint("D", 4, 3)];
        FrameObject Beam(string label, PointObject i, PointObject j) => new(ObjectId.New(), label, story.Id, i.Id, j.Id, blank.Definitions.FrameSections[0].Id)
        {
            MassModifier = 0, WeightModifier = 0, Factors = new(ShearY: 1e9, ShearZ: 1e9)
        };
        var session = new Session(blank);
        session.Execute([.. p.Select(x => new AddPoint(x)), new DrawFrame(Beam("F1", p[0], p[1])), new DrawFrame(Beam("F2", p[2], p[3])),
            new DefineLoadPattern(new(new("LIVE"), LoadPatternType.Live, 0)),
            new AssignPointForce([p[1].Id], new("LIVE"), LoadEditMode.Add, new(0, 0, -Load)),
            new DefineLoadCase(new("L", new(), [new PatternCaseLoad(new("LIVE"), 1)], new LinearStaticOptions()))]);
        return session.Document;
    }

    [Fact]
    public async Task ResultsWindowListsTheSameReactionsAsTheTables()
    {
        var model = Cantilevers();
        var api = new StructuralModel(new Session(model));
        var output = (await api.Analyze.RunCase(new BuildingAnalysis(), "L"))!;
        var members = new MemberResultsViewModel(output.Study);
        Assert.Equal(2, members.Visible.Length);
        members.Select(members.Categories[0], "no matching member");
        Assert.Empty(members.Visible);
        var results = new StudyResultsViewModel(output.Study);
        Assert.Equal("Displacement", results.Caption);
        Assert.Throws<ArgumentOutOfRangeException>(() => results.Select(0));
        var rows = ReactionRow.Of(output.Study);
        // B is free and held by a spring. C is fixed without any reaction. D has neither.
        Assert.Equal(["A", "B", "C"], rows.Select(r => r.Joint.Split(" / ")[0]).Order());
        var b = Assert.IsType<RectangleSection>(model.Definitions.FrameSections[0]);
        double e = model.Definitions.Materials.Single(m => m.Id == b.Material).E;
        double stiffness = 3 * e * b.Width * Math.Pow(b.Depth, 3) / 12 / 64;
        double spring = Load * Spring / (Spring + stiffness) / 1000;
        double Value(string joint) => double.Parse(rows.Single(r => r.Joint.StartsWith(joint, StringComparison.Ordinal)).FZ);
        Assert.Equal(spring, Value("B"), 1e-5);
        Assert.Equal(Load / 1000, Value("A") + Value("B"), 2e-6);
        Assert.Equal(0, Value("C"));
        var table = api.Results.Tables().Create(ResultTableKind.JointReactions, new("L"));
        Assert.Equal(table.Rows.Select(r => string.Join("|", r.Skip(2).Select(x => ((double)x / 1000).ToString("F6")))),
            rows.Select(r => string.Join("|", r.FX, r.FY, r.FZ, r.MX, r.MY, r.MZ)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BothStationFormsMeanTheSame(bool panel)
    {
        var model = Cantilevers();
        var frame = model.Frames[1];
        var session = new Session(model);
        session.Execute([new AssignFrameDistributedLoad([frame.Id], new("LIVE"), LoadEditMode.Add, LoadDirection.Gravity, 1000, 1000),
            new AssignFrameSettings(frame.Id, new(Stations: new(5)))]);
        using var editor = await Open(session.Document);
        int? Stored() => editor.Document.Model.Frames[1].Assignments?.Stations?.Count;
        async Task<int> Reported()
        {
            var output = (await editor.Document.Api.Analyze.RunCase(new BuildingAnalysis(), "L"))!;
            editor.Document.Session.Unlock();
            return output.Study.Result.Store.Frames.Count(s => s.Object == frame.Id);
        }
        async Task Enter(string? count)
        {
            editor.Choose(frame.Id);
            FrameStationsViewModel? dialog = panel ? null : new(editor.Context);
            var form = panel ? (FramePropertiesViewModel)editor.Properties.Content! : null;
            var mode = form?.StationMode ?? dialog!.Mode;
            mode.Selected = mode.Options[count == null ? 0 : 1];
            if (count != null) (form?.Stations ?? dialog!.Count).Text = count;
            Assert.True(await (form?.Commit() ?? dialog!.Commit()), form?.Message + dialog?.Message);
            dialog?.Dispose();
        }
        Assert.Equal(5, await Reported());
        await Enter("2");
        Assert.Equal((2, 2), (Stored(), await Reported()));
        await Enter(null);
        Assert.Equal((null, 9), (Stored(), await Reported()));
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Equal(2, Stored());
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Equal(5, Stored());
        await editor.Document.RedoCommand.ExecuteAsync(null);
        Assert.Equal(2, Stored());
    }

    /// <summary>A general section needs the centroid, so neither field may change alone.</summary>
    [Fact]
    public async Task SectionAndInsertionPointChangeTogether()
    {
        var session = new Session(Cantilevers());
        var id = session.Document.Frames[0].Id;
        var rectangle = session.Document.Frames[0].Section;
        var general = new GeneralSection(new("G"), session.Document.Definitions.Materials[0].Id, 0.15, 1e-3, 2e-3, 3e-3, 0.1, 0.1);
        session.Execute([new DefineFrameSection(general), new AssignFrameSettings(id, new(CardinalPoint: 8))]);
        using var editor = await Open(session.Document);
        var history = editor.Document.Session.History;
        (FrameSectionId, int) State() => (editor.Document.Model.Frames[0].Section, FrameSettings.Of(editor.Document.Model.Frames[0]).CardinalPoint);
        async Task<FramePropertiesViewModel> Change(FrameSectionId section, int cardinal)
        {
            editor.Choose(id);
            var form = (FramePropertiesViewModel)editor.Properties.Content!;
            form.Section.Selected = form.Section.Options.Single(o => Equals(o.Value, section));
            form.Cardinal.Selected = form.Cardinal.Options.Single(o => Equals(o.Value, cardinal));
            await form.Commit();
            return form;
        }
        editor.Analysis.Selected = "Case L";
        await editor.Analysis.Run();
        editor.Analysis.UnlockCommand.Execute(null);
        var before = editor.Document.Model;
        // General with point 8 is refused. The model, the history and the results stay.
        var refused = await Change(general.Id, 8);
        Assert.True(refused.Failed);
        Assert.Contains("MS1502", refused.Message);
        Assert.Same(before, editor.Document.Model);
        Assert.True(editor.Analysis.HasResults && !history.CanUndo);
        refused.Reset();

        Assert.False((await Change(general.Id, 10)).Failed);
        Assert.Equal((general.Id, 10), State());
        Assert.False(editor.Analysis.HasResults);
        Assert.False((await Change(rectangle, 8)).Failed);
        Assert.Equal((rectangle, 8), State());
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Equal((general.Id, 10), State());
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Same(before, editor.Document.Model);
        Assert.False(history.CanUndo);
        await editor.Document.RedoCommand.ExecuteAsync(null);
        Assert.Equal((general.Id, 10), State());
        // The API sends the same batch.
        editor.Document.Api.Execute([new AssignSection(id, rectangle), new AssignFrameSettings(id, new(CardinalPoint: 8))]);
        Assert.Equal((rectangle, 8), State());
    }

    [Fact]
    public async Task AnalysisAllowsInspectionButRejectsConcurrentWork()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        var solver = new MeddlingSolver
        {
            Meanwhile = () =>
            {
                Interlocked.Increment(ref calls);
                entered.TrySetResult();
                release.Task.Wait(Limit);
            }
        };
        using var editor = await Open(Cantilevers(), solver);
        editor.Analysis.Selected = "Case L";
        editor.Drawing.ToolIndex = 2;
        await editor.Drawing.Pick(new(1, 2, 0));
        var run = editor.Analysis.Run();
        try
        {
            await entered.Task.WaitAsync(Limit);
            Assert.True(editor.Operation.CanInspect);
            Assert.False(editor.Drawing.IsActive);
            Assert.Null(editor.Drawing.First);
            var plan = new Structural.Hosts.Viewport.ViewportViewModel { Plan = true };
            var other = new Structural.Hosts.Viewport.ViewportViewModel();
            plan.Wheel(120);
            plan.Drag(new(35, 42), true);
            var size = new System.Windows.Size(640, 480);
            var point = new V3(4, 3, 0);
            Assert.Equal(point, plan.Snap(plan.Screen(point, size), size));
            Assert.NotEqual(other.Zoom, plan.Zoom);
            Assert.Equal(1, other.Zoom);
            var frame = editor.Document.Model.Frames[1];
            editor.Choose(frame.Id);
            Assert.Equal(frame.Id, editor.Selection.Current!.Id);
            Assert.False(editor.Selection.DeleteCommand.CanExecute(null));
            Assert.NotNull(await editor.Document.Submit([new DefineGroup(new("Busy"))]));
            await editor.Analysis.Run();
            Assert.Equal(1, calls);
            editor.Operation.Cancel();
        }
        finally
        {
            release.TrySetResult();
            await run;
        }
        Assert.Null(editor.Document.Session.Output);
        Assert.False(editor.Document.Session.History.CanUndo);
    }

    [Fact]
    public async Task EditorsWithSharedIdsOwnIndependentSubscriptions()
    {
        var model = Cantilevers();
        using var first = await Open(model);
        using var second = await Open(model);
        first.Choose(model.Frames[1].Id);
        Assert.Null(await first.Document.Submit([new DefineGroup(new("First"))]));
        Assert.Empty(second.Chosen.Ids);
        Assert.Same(model, second.Document.Model);
        Assert.False(second.Document.Session.History.CanUndo);
        first.Dispose();
        first.Dispose();
        int callbacks = 0;
        first.Selection.DeleteCommand.CanExecuteChanged += (_, _) => callbacks++;
        first.Chosen.Set([]);
        first.Choose(model.Frames[0].Id);
        Assert.Empty(first.Chosen.Ids);
        Assert.Equal(0, callbacks);
        second.Choose(model.Frames[0].Id);
        Assert.True(second.Selection.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public async Task RefreshRetryDoesNotReplayTheEdit()
    {
        using var editor = await Open(Cantilevers());
        var doc = editor.Document;
        var refresh = doc.Refresh;
        doc.Refresh = (_, _) => throw new InvalidOperationException();
        editor.Choose(doc.Model.Frames[0].Id);
        using var form = new FrameDistributedLoadViewModel(editor.Context);
        form.Mode.Selected = form.Mode.Options[0];
        form.Uniform.Text = "12";
        Assert.False(await form.Commit());
        Assert.Equal(DocumentViewModel.RefreshWarning, form.Message);
        Assert.Equal(12000d, Assert.Single(doc.Model.Loads!.FrameDistributed).Start);
        Assert.False(await form.Commit());
        var version = doc.Model.Version;
        Assert.True(doc.IsDirty);
        Assert.False(editor.Drawing.CanDraw);
        doc.Refresh = refresh;
        await doc.RetryCommand.ExecuteAsync(null);
        Assert.Equal(version, doc.Model.Version);
        Assert.Single(doc.Model.Loads!.FrameDistributed);
        Assert.True(doc.CanEdit);
        await doc.UndoCommand.ExecuteAsync(null);
        Assert.False(doc.Session.History.CanUndo);
    }

    [Fact]
    public async Task DeleteAndHistoryFollowTheSelectionAndTheLock()
    {
        using var editor = await Open(Cantilevers());
        var delete = editor.Selection.DeleteCommand;
        int told = 0;
        delete.CanExecuteChanged += (_, _) => told++;
        var frame = editor.Document.Model.Frames[1];
        editor.Choose(frame.Id);
        Assert.True(delete.CanExecute(null));
        told = 0;
        editor.Selection.ClearCommand.Execute(null);
        // The panel still shows the frame, but nothing is selected.
        Assert.Equal(frame.Id, editor.Selection.Current!.Id);
        Assert.False(delete.CanExecute(null));
        Assert.True(told > 0);
        int changes = 0;
        editor.Chosen.Changed += () => changes++;
        Assert.Null(await editor.Document.Submit([new DefineGroup(new("Passive"))]));
        await editor.Document.UndoCommand.ExecuteAsync(null);
        await editor.Document.RedoCommand.ExecuteAsync(null);
        Assert.Empty(editor.Chosen.Ids);
        Assert.False(delete.CanExecute(null));
        Assert.Equal(0, changes);
        var other = editor.Document.Model.Frames[0].Id;
        editor.Chosen.Set([other]);
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Equal(frame.Id, editor.Selection.Current!.Id);
        Assert.Equal(other, Assert.Single(editor.Chosen.Ids));
        Assert.Equal(1, changes);
        editor.Chosen.Set([]);
        editor.Chosen.Toggle(frame.Id);
        Assert.True(delete.CanExecute(null));
        editor.Chosen.Toggle(frame.Id);
        Assert.False(delete.CanExecute(null));

        // The joints go too, because a loose joint cannot be analysed.
        editor.Choose(frame.Id);
        editor.Chosen.Add([frame.I, frame.J]);
        await delete.ExecuteAsync(null);
        Assert.Equal((1, 2), (editor.Document.Model.Frames.Length, editor.Document.Model.Points.Length));
        Assert.True(editor.Document.UndoCommand.CanExecute(null));
        Assert.Empty(editor.Chosen.Ids);
        editor.Choose(other);
        editor.Analysis.Selected = "Case L";
        await editor.Analysis.Run();
        Assert.True(editor.Analysis.IsLocked && !editor.Chosen.Ids.IsEmpty);
        Assert.False(delete.CanExecute(null) || editor.Document.UndoCommand.CanExecute(null));
        // The lock is reported through the context of the window, so the buttons hear of it a moment later.
        var buttons = new[] { delete, editor.Document.UndoCommand }.Select(command =>
        {
            var heard = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            command.CanExecuteChanged += (_, _) => heard.TrySetResult();
            return heard.Task;
        }).ToArray();
        editor.Analysis.UnlockCommand.Execute(null);
        await Task.WhenAll(buttons).WaitAsync(Limit);
        Assert.True(delete.CanExecute(null) && editor.Document.UndoCommand.CanExecute(null));
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Equal(2, editor.Document.Model.Frames.Length);
        Assert.True(editor.Document.RedoCommand.CanExecute(null));

        // With no object left there is nothing to delete.
        editor.Selection.AllCommand.Execute(null);
        await delete.ExecuteAsync(null);
        Assert.Empty(editor.Document.Model.Points);
        Assert.False(delete.CanExecute(null));
    }

    [Fact]
    public async Task ReplacedRunIsNotReportedAsComplete()
    {
        var solver = new MeddlingSolver();
        using var editor = await Open(Cantilevers(), solver);
        editor.Analysis.Selected = "Case L";
        solver.Meanwhile = () => editor.Document.Session.Execute(new DefineGroup(new("G")));
        await editor.Analysis.Run();
        Assert.Contains("dropped", editor.Operation.Status);
        Assert.False(editor.Analysis.HasResults || editor.Analysis.IsLocked);
        solver.Meanwhile = null;
        await editor.Analysis.Run();
        Assert.StartsWith("Preview complete", editor.Operation.Status);
        Assert.True(editor.Analysis.HasResults);
    }

    [Fact]
    public async Task SavingWaitsForASlowRecoveryWrite()
    {
        var copy = new PausedCopy();
        using var editor = await Open(BlankModel.Create(), recovery: copy);
        var document = editor.Document;
        Assert.Null(await document.Submit([new DefineGroup(new("G"))]));
        var slow = document.Autosave();
        await copy.Started.WaitAsync(Limit);
        var second = document.Autosave();
        windows.File = Path.Combine(folder, "A.mstructural");
        var save = document.Save();
        // The file is written, and only the recovery copy is left to remove.
        Assert.True(SpinWait.SpinUntil(() => !document.IsDirty, Limit));
        Assert.False(save.IsCompleted);
        copy.Continue();
        await save.WaitAsync(Limit);
        await slow.WaitAsync(Limit);
        await second.WaitAsync(Limit);
        Assert.Null(copy.Stored);
        Assert.Equal((1, false), (copy.Writes, copy.Overlapped));
        Assert.Equal(("A.mstructural", false), (document.Heading, document.IsDirty));

        // Later edits are kept again, and the same version is written once.
        Assert.Null(await document.Submit([new DefineGroup(new("H"))]));
        copy.Continue();
        Assert.True(await document.Autosave().WaitAsync(Limit));
        Assert.True(await document.Autosave().WaitAsync(Limit));
        Assert.Same(document.Model, copy.Stored);
        Assert.Equal(2, copy.Writes);
    }

    [Fact]
    public async Task ClosingWaitsForASlowRecoveryWrite()
    {
        var copy = new PausedCopy();
        var editor = await Open(BlankModel.Create(), recovery: copy);
        var document = editor.Document;
        Assert.Null(await document.Submit([new DefineGroup(new("G"))]));
        var slow = document.Autosave();
        await copy.Started.WaitAsync(Limit);
        // Undo makes the document clean, but the write still runs.
        await document.UndoCommand.ExecuteAsync(null);
        Assert.True(!document.IsDirty && document.HasPendingWork);
        await document.RedoCommand.ExecuteAsync(null);
        windows.Choice = UnsavedChoice.Discard;
        Assert.True(await document.MayClose());
        var end = document.EndRecovery();
        Assert.False(end.IsCompleted);
        copy.Continue();
        await end.WaitAsync(Limit);
        await slow.WaitAsync(Limit);
        // The timer may tick once more before the window is gone.
        Assert.False(await document.Autosave().WaitAsync(Limit));
        editor.Dispose();
        editor.Dispose();
        Assert.Null(copy.Stored);
        Assert.Equal((1, false, true), (copy.Writes, copy.Overlapped, copy.Disposed));
    }

    [Fact]
    public async Task FailedRecoveryWriteIsReportedAndRepeated()
    {
        var copy = new PausedCopy { Failure = new IOException("Disk full.") };
        using var editor = await Open(BlankModel.Create(), recovery: copy);
        Assert.Null(await editor.Document.Submit([new DefineGroup(new("G"))]));
        copy.Continue();
        Assert.False(await editor.Document.Autosave().WaitAsync(Limit));
        Assert.Contains("Disk full.", editor.Operation.Status);
        copy.Failure = null;
        copy.Continue();
        Assert.True(await editor.Document.Autosave().WaitAsync(Limit));
        Assert.Same(editor.Document.Model, copy.Stored);
    }
}
