using Structural.Analysis.AnalysisCases;
using Structural.Application.Commands;
using Structural.Application.Files;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Desktop;
using Xunit;

namespace Architecture;

/// <summary>The editor works through its ViewModels alone. No window is created here.</summary>
public sealed class EditorViewModelChecks : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "mStructural-" + Guid.NewGuid().ToString("N"));
    private readonly FakeWindows windows = new();

    public EditorViewModelChecks() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, true);

    private static PhysicalModel Sample() => ModelFiles.Read(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k"));

    private async Task<EditorViewModel> Open(PhysicalModel model, IRecoveryCopy? recovery = null, string? destination = null)
    {
        var editor = EditorFactory.Create(new(new Session(model) { LockAfterAnalysis = true }, "Model", destination), new BuildingAnalysis(), windows, recovery);
        await editor.Load();
        return editor;
    }

    [Fact]
    public async Task DrawingNeedsTwoClicksAndSelectsTheNewFrame()
    {
        using var editor = await Open(BlankModel.Create());
        editor.Drawing.ToolIndex = 2;
        await editor.Drawing.Pick(new(0, 0, 0));
        Assert.Equal(new V3(0, 0, 0), editor.Drawing.First);
        Assert.Empty(editor.Document.Model.Frames);
        // Another level cancels the first point.
        editor.Drawing.LevelIndex = 1;
        Assert.Null(editor.Drawing.First);
        await editor.Drawing.Pick(new(0, 0, 0));
        await editor.Drawing.Pick(new(4, 0, 0));
        var frame = Assert.Single(editor.Document.Model.Frames);
        Assert.Equal("L01", frame.Story.Value);
        Assert.Equal(frame.Id, editor.Selection.Current!.Id);
        Assert.Equal(3, editor.Explorer.Rows.Length);
        Assert.True(editor.Document.IsDirty);
        Assert.EndsWith("*", editor.Document.Heading);
        await editor.Document.UndoCommand.ExecuteAsync(null);
        Assert.Empty(editor.Document.Model.Frames);
        Assert.False(editor.Document.IsDirty);
        Assert.Null(editor.Selection.Current);
    }

    [Fact]
    public async Task LevelsFollowTheStoryTable()
    {
        using var editor = await Open(BlankModel.Create());
        editor.Drawing.LevelIndex = 2;
        Assert.Null(await editor.Document.Submit([new RenameDefinition(DefinitionKind.Story, "L02", "Roof")]));
        Assert.Equal(2, editor.Drawing.LevelIndex);
        Assert.StartsWith("Roof", editor.Drawing.Levels[2]);
        Assert.Null(await editor.Document.Submit([new DefineStories([.. editor.Document.Model.Definitions.Stories.Where(s => s.Id.Value != "L01").Select(s => s.Id.Value == "L02" ? s with { Height = 6 } : s)])]));
        Assert.Equal(1, editor.Drawing.LevelIndex);
        Assert.Equal(3, editor.Drawing.Levels.Length);
    }

    [Fact]
    public async Task FramePanelSendsOnlyWhatChanged()
    {
        using var editor = await Open(Sample());
        var frame = editor.Document.Model.Frames[0];
        editor.Choose(frame.Id);
        var form = Assert.IsType<FramePropertiesViewModel>(editor.Properties.Content);
        var before = editor.Document.Model;
        Assert.True(await form.Commit());
        Assert.Same(before, editor.Document.Model);
        // N per mm as shown becomes N per m as stored.
        editor.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "N, mm");
        form.EndJ[5].Text = "3000";
        form.Factors[3].Text = "0.5";
        Assert.True(await form.Commit(), form.Message);
        var after = editor.Document.Model.Frames[0];
        Assert.Equal(3.0, after.Assignments!.Releases.J.M3!.Value, 12);
        Assert.Equal((0.5, 1.0), (after.Factors!.Iz, after.Factors.Iy));
        Assert.Equal(frame.Section, after.Section);
        Assert.True(editor.Document.Session.History.CanUndo);
        // A refused edit leaves the model and tells why in the panel.
        form = (FramePropertiesViewModel)editor.Properties.Content!;
        form.EndI[0].Text = "0";
        form.EndJ[0].Text = "0";
        Assert.False(await form.Commit());
        Assert.True(form.Failed);
        Assert.Contains("MS1501", form.Message);
        Assert.Equal(after, editor.Document.Model.Frames[0]);
    }

    [Fact]
    public async Task JointAndShellPanelsEditTheirObjects()
    {
        using var editor = await Open(Sample());
        var point = editor.Document.Model.Points.Last();
        editor.Choose(point.Id);
        var joint = Assert.IsType<PointPropertiesViewModel>(editor.Properties.Content);
        ((NumericField)joint.Groups[0].Fields[0]).Text = (point.Position.X + 0.25).ToString();
        ((FlagField)joint.Groups[1].Fields[2]).IsChecked = true;
        Assert.True(await joint.Commit(), joint.Message);
        var moved = editor.Document.Model.Points.Single(p => p.Id == point.Id);
        Assert.Equal(point.Position.X + 0.25, moved.Position.X, 12);
        Assert.Equal(point.Restraints | Restraint.U3, moved.Restraints);
        await editor.Document.UndoCommand.ExecuteAsync(null);

        var wall = editor.Document.Model.Areas[0];
        editor.Choose(wall.Id);
        var shell = Assert.IsType<AreaPropertiesViewModel>(editor.Properties.Content);
        Assert.Null(shell.Diaphragm);
        shell.Modeling.Selected = shell.Modeling.Options.Single(o => Equals(o.Value, ShellModelingType.ShellThick));
        Assert.True(await shell.Commit(), shell.Message);
        Assert.Equal($"{wall.Section.Value}-ShellThick", editor.Document.Model.Areas[0].Section.Value);
        Assert.Equal(wall.Modifiers, editor.Document.Model.Areas[0].Modifiers);
    }

    [Fact]
    public async Task PreciseDrawingTakesJointsFromTheViewOrTheList()
    {
        using var editor = await Open(Sample());
        var model = editor.Document.Model;
        var corner = model.Areas[0].Corners;
        // A triangle on the diagonal of an existing wall, below another label.
        ObjectId[] joints = [corner[0], corner[1], corner[2]];
        editor.BeginDraw("Wall");
        var form = Assert.IsType<DrawMemberViewModel>(editor.Properties.Content);
        Assert.Equal("Enter a label.", form.Blocked);
        form.Label.Text = "W9";
        Assert.Equal("Choose every point.", form.Blocked);
        foreach (int i in new[] { 0, 1, 2 }) form.Pick(joints[i]);
        Assert.Contains("different", form.Pick(joints[0]));
        Assert.Null(form.Blocked);
        Assert.True(await form.Commit(), form.Message);
        var drawn = Assert.Single(editor.Document.Model.Areas, a => a.Label == "W9");
        Assert.Equal(joints, drawn.Corners.ToArray());
        Assert.Equal(drawn.Id, editor.Selection.Current!.Id);
    }

    [Fact]
    public async Task ExplorerFiltersKeepsBranchesOpenAndSelects()
    {
        using var editor = await Open(Sample());
        var explorer = editor.Explorer;
        explorer.Filter = "column";
        Assert.Equal(12, explorer.Shown.Length);
        explorer.Selected = explorer.Shown[3];
        Assert.Equal(explorer.Shown[3].Item.Id, editor.Selection.Current!.Id);
        Assert.Equal([explorer.Shown[3].Item.Id], editor.Chosen.Ids.ToArray());
        // An object outside the filter clears it.
        editor.Choose(editor.Document.Model.Points[0].Id);
        Assert.Equal("", explorer.Filter);
        explorer.Reveal("Materials");
        Assert.Null(await editor.Document.Submit([new RenameDefinition(DefinitionKind.Material, "C", "C40")]));
        var properties = explorer.Roots[0].Children.Single(n => n.Key == "Properties");
        var materials = properties.Children.Single(n => n.Key == "Materials");
        Assert.True(properties.IsExpanded && materials.IsExpanded);
        Assert.Contains(materials.Children, n => n.Text == "C40");
    }

    [Fact]
    public async Task AnalysisLocksTheModelAndListsCasesByName()
    {
        using var editor = await Open(Sample());
        var dead = editor.Document.Model.Definitions.LoadPatterns[0].Id;
        Assert.Null(await editor.Document.Submit([new DefineLoadCase(new("G", new(), [new PatternCaseLoad(dead, 2)], new LinearStaticOptions()))]));
        editor.Analysis.Selected = "Case missing";
        Assert.False(editor.Analysis.RunCommand.CanExecute(null));
        await editor.Analysis.Run();
        Assert.Null(editor.Document.Session.Output);
        editor.Analysis.Selected = "Case G";
        Assert.Null(await editor.Document.Submit([new RenameDefinition(DefinitionKind.LoadCase, "G", "Twice dead")]));
        Assert.Equal("Case Twice dead", editor.Analysis.Selected);
        Assert.Equal("Case Twice dead", editor.Analysis.Cases[^2]);
        Assert.False(editor.Analysis.ResultsCommand.CanExecute(null));
        editor.Analysis.Selected = "Gravity";
        await editor.Analysis.Run();
        double once = editor.Document.Session.Output!.Study.Result.Base[2];
        editor.Analysis.Selected = "Case Twice dead";
        await editor.Analysis.Run();
        Assert.Equal(2 * once, editor.Document.Session.Output!.Study.Result.Base[2], 6);
        Assert.True(editor.Analysis.IsLocked);
        editor.Analysis.ResultsCommand.Execute(null);
        Assert.Single(windows.Studies);
        var frame = editor.Document.Model.Frames[0];
        editor.Choose(frame.Id);
        var form = (FramePropertiesViewModel)editor.Properties.Content!;
        Assert.False(form.IsEditable);
        Assert.False(form.CanCommit);
        editor.Analysis.UnlockCommand.Execute(null);
        Assert.True(form.IsEditable);
        await editor.Selection.DeleteCommand.ExecuteAsync(null);
        Assert.DoesNotContain(editor.Document.Model.Frames, f => f.Id == frame.Id);
        Assert.False(editor.Analysis.HasResults);
    }

    [Fact]
    public async Task TablesShowEveryCaseAndSayWhenTheyAreOld()
    {
        using var editor = await Open(Sample());
        var dead = editor.Document.Model.Definitions.LoadPatterns[0].Id;
        Assert.DoesNotContain("All cases and combinations", editor.Analysis.Cases);
        Assert.Null(await editor.Document.Submit([
            new DefineLoadCase(new("G", new(), [new PatternCaseLoad(dead, 1)], new LinearStaticOptions())),
            new DefineLoadCase(new("M", new(), [], new ModalOptions(3))),
            new DefineLoadCase(new("B", new(), [new PatternCaseLoad(dead, 1)], new BucklingOptions(1, 1e-6))),
            new DefineCombination(new("ULS", CombinationKind.LinearAdd, [new("G", 1.35)])),
            new DefineCombination(new("ENV", CombinationKind.Envelope, [new("G", 1), new("ULS", 1, true)]))]));
        editor.Analysis.Selected = editor.Analysis.Cases[^1];
        Assert.False(editor.Analysis.TablesCommand.CanExecute(null));
        await editor.Analysis.Run();
        Assert.Contains("1 cases cannot run", editor.Operation.Status);
        editor.Analysis.TablesCommand.Execute(null);
        using var tables = windows.Tables.Single();
        await tables.Loading;
        Assert.Equal(["G", "M", "Combination ULS", "Combination ENV"], tables.Sources.Select(s => s.Text));
        Assert.Contains("Case B", tables.Skipped);
        int fz = tables.Headers.ToList().IndexOf("FZ (kN)");
        double weight = editor.Document.Session.Output!.Study.Result.Base[2];
        Assert.Equal(weight / 1000, double.Parse(tables.Rows.Single()[fz]), 1e-2);

        var build = tables.BuildShape;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tables.BuildShape = async (source, _) =>
        {
            await release.Task;
            return await build(source, CancellationToken.None);
        };
        var superseded = tables.ShapeCommand.ExecuteAsync(null);
        tables.Source = tables.Sources[2];
        release.SetResult();
        await superseded;
        Assert.Empty(windows.Studies);
        tables.BuildShape = build;
        await tables.Loading;
        Assert.Equal(1.35 * weight / 1000, double.Parse(tables.Rows.Single()[fz]), 1e-2);
        await tables.ShapeCommand.ExecuteAsync(null);
        Assert.Contains("Combination ULS", Assert.Single(windows.Studies));
        tables.Source = tables.Sources[3];
        await tables.Loading;
        Assert.Equal(["Max", "Min"], tables.Rows.Select(r => r[0]));
        await tables.ShapeCommand.ExecuteAsync(null);
        Assert.Single(windows.Studies);
        Assert.Contains("not one shape", tables.Message);

        tables.Kind = tables.Kinds.Single(k => k.Text == "Frame Forces");
        await tables.Loading;
        int every = tables.Rows.Count;
        tables.Filter = editor.Document.Model.Frames[0].Label;
        Assert.InRange(tables.Rows.Count, 1, every - 1);
        windows.File = Path.Combine(folder, "forces.csv");
        var writing = tables.ExportCommand.ExecuteAsync(null);
        editor.Units.Current = UnitDisplayService.Sets[1];
        await writing;
        var lines = File.ReadAllLines(windows.File);
        Assert.Equal(every + 1, lines.Length);
        Assert.StartsWith("Story,Frame,Element,Station (m),Step,P (kN)", lines[0]);
        Assert.Contains("P (N)", tables.Headers);

        // The modal case has only its own table.
        tables.Filter = "";
        tables.Source = tables.Sources[1];
        await tables.Loading;
        Assert.Equal(3, tables.Rows.Count);
        Assert.Single(tables.Kinds);

        Assert.Equal("", tables.Stale);
        editor.Analysis.UnlockCommand.Execute(null);
        Assert.Null(await editor.Document.Submit([new DefineLoadPattern(new(new("NEW"), LoadPatternType.Live, 0))]));
        Assert.NotEqual("", tables.Stale);
        Assert.Equal(3, tables.Rows.Count);
        tables.Source = tables.Sources[0];
        release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        tables.BuildShape = async (source, _) =>
        {
            await release.Task;
            return await build(source, CancellationToken.None);
        };
        var closing = tables.ShapeCommand.ExecuteAsync(null);
        tables.Dispose();
        release.SetResult();
        await closing;
        Assert.Single(windows.Studies);
    }

    [Fact]
    public async Task ClosingAsksSavesOrStays()
    {
        string file = Path.Combine(folder, "A.mstructural");
        using var editor = await Open(BlankModel.Create());
        Assert.True(await editor.Document.MayClose());
        Assert.Null(await editor.Document.Submit([new DefineGroup(new("G"))]));
        windows.Choice = UnsavedChoice.Cancel;
        Assert.False(await editor.Document.MayClose());
        windows.Choice = UnsavedChoice.Save;
        // Cancelling the file picker keeps the window open too.
        Assert.False(await editor.Document.MayClose());
        windows.File = file;
        Assert.True(await editor.Document.MayClose());
        Assert.Equal(("A.mstructural", false), (editor.Document.Heading, editor.Document.IsDirty));
        Assert.Equal("G", NativeBuilding.ReadPhysical(file).Definitions.Groups.Single().Name);
        Assert.Null(await editor.Document.Submit([new DefineGroup(new("H"))]));
        windows.Choice = UnsavedChoice.Discard;
        Assert.True(await editor.Document.MayClose());
        Assert.True(editor.Document.IsDirty);
    }

    [Fact]
    public async Task FilesOpenInNewWindowsAndExchangeText()
    {
        using var editor = await Open(Sample());
        windows.File = Path.Combine(folder, "Out.e2k");
        await editor.Files.Export(windows.File);
        Assert.Equal("Export report", Assert.Single(windows.Reports).Title);
        await editor.Files.Import(windows.File);
        Assert.Equal(("Out.e2k", (string?)null), (windows.Opened.Single().Name, windows.Opened[0].Destination));
        Assert.Equal(24, windows.Opened[0].Session.Document.Frames.Length);
        string native = Path.Combine(folder, "B.mstructural");
        NativeBuilding.SavePhysical(native, BlankModel.Create());
        await editor.Files.Open(native);
        Assert.Equal(native, windows.Opened.Last().Destination);
        await editor.Files.Open(Path.Combine(folder, "Missing.mstructural"));
        Assert.Equal(2, windows.Opened.Count);
        Assert.Contains("Missing", editor.Operation.Status);
        using var form = new NewModelViewModel(editor.Context, m => windows.OpenEditor(new(new Session(m), "Untitled")));
        form.Stories.Text = "2.5";
        Assert.False(form.CanCommit);
        form.Stories.Text = "5";
        Assert.True(await form.Commit());
        Assert.Equal(6, windows.Opened.Last().Session.Document.Definitions.Stories.Length);
        editor.Inspect(editor.Document.Model.Frames[0].Id);
        Assert.Single(windows.Frames);
    }

    [Fact]
    public async Task FailedSaveRetainsDestinationAndDirtyHistory()
    {
        var session = new Session(BlankModel.Create());
        using var editor = EditorFactory.Create(new(session, "A", "A.mstructural"),
            new BuildingAnalysis(), windows, store: new FailingModelStore());
        await editor.Load();
        Assert.Null(await editor.Document.Submit([new DefineGroup(new("G"))]));
        await editor.Document.SaveTo("B.mstructural");
        Assert.Contains("Test write failed", editor.Operation.Status);
        Assert.Equal("A.mstructural", editor.Document.Destination);
        Assert.True(editor.Document.IsDirty);
        Assert.True(session.History.CanUndo);
    }

    [Fact]
    public void CleanupFailureStillReleasesRecoveryOwnership()
    {
        var copy = new RecoveryStore(folder).Begin();
        var held = Assert.Single(Directory.GetFiles(folder, "*.lock"));
        // A directory in place of the description makes File.Delete fail on Windows.
        Directory.CreateDirectory(Path.ChangeExtension(held, ".json"));
        Assert.Throws<UnauthorizedAccessException>(copy.Dispose);
        Assert.False(File.Exists(held));
    }

    [Fact]
    public async Task RecoveryCopyOutlivesOnlyACrash()
    {
        var store = new RecoveryStore(Path.Combine(folder, "Recovery"));
        var editor = await Open(BlankModel.Create(), store.Begin(), Path.Combine(folder, "Tower.mstructural"));
        await editor.Document.Autosave();
        Assert.Empty(Directory.GetFiles(Path.Combine(folder, "Recovery"), "*.mstructural"));
        Assert.Null(await editor.Document.Submit([new DefineGroup(new("G"))]));
        await editor.Document.Autosave();
        Assert.Single(Directory.GetFiles(Path.Combine(folder, "Recovery"), "*.mstructural"));
        // The document is still open, so nobody may recover it.
        Assert.Empty(store.Abandoned());
        editor.Dispose();
        Assert.Empty(Directory.GetFiles(Path.Combine(folder, "Recovery")));

        store.Begin().Leave(editor.Document.Model, "Tower", "C:/Tower.mstructural");
        File.WriteAllText(Path.Combine(folder, "Recovery", "broken.json"), "{");
        Assert.Equal("Tower", Assert.Single(store.Abandoned()).Name);
        DocumentViewModel? opened = null;
        using var form = new RecoveryViewModel(editor.Context, store, start => opened = new(start, new OperationViewModel(), windows, new(new ModelStore()), store.Begin()));
        await form.RestoreCommand.ExecuteAsync(null);
        Assert.True(opened!.IsDirty);
        Assert.Equal("C:/Tower.mstructural", opened.Destination);
        Assert.Equal("G", opened.Model.Definitions.Groups.Single().Name);
        Assert.Empty(form.Rows);
        // The restored window has its own copy, so a second crash loses nothing.
        Assert.Single(Directory.GetFiles(Path.Combine(folder, "Recovery"), "*.mstructural"));
        opened.Dispose();

        store.Begin().Leave(editor.Document.Model, "Old");
        using var other = new RecoveryViewModel(editor.Context, store, _ => throw new InvalidOperationException());
        other.DiscardCommand.Execute(null);
        Assert.Single(store.Abandoned());
        other.DiscardCommand.Execute(null);
        Assert.Empty(store.Abandoned());
    }
}
