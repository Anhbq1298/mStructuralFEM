using CommunityToolkit.Mvvm.Messaging;
using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Desktop;
using Structural.Hosts.Viewport;
using Xunit;

namespace Architecture;

/// <summary>Managers and editors of definitions, without a window.</summary>
public sealed class DefinitionFormChecks
{
    private static FormContext Open() =>
        new(new Session(BuildingTemplate.Create([6], [4], 1, 3)), new(new WeakReferenceMessenger()), new());

    private static async Task Commit(DialogViewModelBase form)
    {
        using (form) Assert.True(await form.Commit(), form.Blocked + form.Message);
    }

    [Fact]
    public async Task RenamingASectionKeepsItsKeyAndFrames()
    {
        var context = Open();
        var before = context.Model;
        var form = new FrameSectionEditorViewModel(context, "B300x500", "B300x500");
        Assert.Equal(("0.5", "0.3"), (form.Sizes[0].Text, form.Sizes[1].Text));
        form.Name.Text = "B300x700";
        context.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "N, mm");
        Assert.Equal("500", form.Sizes[0].Text);
        form.Sizes[0].Text = "700";
        form.Modifiers[4].Text = "0.35";
        await Commit(form);
        var section = Assert.IsType<RectangleSection>(context.Model.Definitions.FrameSections.Single(s => s.Id.Value == "B300x500"));
        Assert.Equal("B300x700", context.Model.Definitions.NameOf(section.Id));
        Assert.Equal((0.7, 0.3, 0.35), (section.Depth, section.Width, section.Modifiers!.I22));
        Assert.Equal(4, context.Model.Frames.Count(f => f.Section == section.Id));
        Assert.Equal(before.Frames, context.Model.Frames);
        // The list shows the name. The editor opens by key and shows the name too.
        var manager = new DefinitionManagerViewModel(context, DefinitionFamilies.FrameSections);
        Assert.Equal("B300x500", manager.Rows.Single(r => r.Name == "B300x700").Key);
        Assert.Equal("B300x700", new FrameSectionEditorViewModel(context, "B300x500", "B300x500").Name.Text);
        Assert.Contains(DefinitionOptions.FrameSections(context.Model), o => o.Text.StartsWith("B300x700"));
        // A new section may take the name that is free now.
        var again = new FrameSectionEditorViewModel(context, null, null);
        again.Name.Text = "B300x500";
        await Commit(again);
        Assert.Equal(4, context.Model.Frames.Count(f => f.Section == section.Id));
        Assert.Equal("B300x500~2", context.Model.Definitions.KeyOf(DefinitionKind.FrameSection, "B300x500"));
        context.Session.Undo();
        context.Session.Undo();
        Assert.Same(before, context.Model);
    }

    [Fact]
    public async Task CopiesGetANewNameAndLeaveTheOriginal()
    {
        var context = Open();
        var form = new FrameSectionEditorViewModel(context, null, "B300x500");
        Assert.Equal("B300x500-2", form.Name.Text);
        form.Name.Text = "C400x400";
        Assert.Contains("already exists", form.Blocked);
        form.Name.Text = " ";
        Assert.False(form.CanCommit);
        form.Name.Text = "Copy";
        await Commit(form);
        Assert.DoesNotContain(context.Model.Frames, f => f.Section.Value == "Copy");
        Assert.Contains(context.Model.Definitions.FrameSections, s => s.Id.Value == "B300x500");
    }

    [Fact]
    public async Task MaterialKeepsASeparateMassDensityUntilTheWeightChanges()
    {
        var context = Open();
        var steel = new Material(new("Steel"), MaterialKind.Steel, 210e9, 0.3, 78500, 5000);
        context.Session.Execute(new DefineMaterial(steel));
        var form = new MaterialViewModel(context, "Steel", "Steel");
        form.Fy.Text = "355000";
        await Commit(form);
        var after = context.Model.Definitions.Materials.Single(m => m.Id.Value == "Steel");
        Assert.Equal((5000d, 355e6), (after.MassDensity, after.Fy));
        form = new MaterialViewModel(context, "Steel", "Steel");
        form.Weight.Text = "98.0665";
        await Commit(form);
        Assert.Equal(10000, context.Model.Definitions.Materials.Single(m => m.Id.Value == "Steel").MassDensity, 1e-9);
    }

    [Fact]
    public async Task DeleteNamesTheUsersAndAsksOnce()
    {
        var context = Open();
        context.Session.Execute(new DefineFrameSection(new RectangleSection(new("Spare"), new("Concrete"), 0.2, 0.2)));
        using var manager = new DefinitionManagerViewModel(context, DefinitionFamilies.FrameSections);
        manager.Selected = manager.Rows.Single(r => r.Name == "B300x500");
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.True(manager.Failed);
        Assert.Contains("is used by 4", manager.Message);
        manager.Selected = manager.Rows.Single(r => r.Name == "Spare");
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.Contains(context.Model.Definitions.FrameSections, s => s.Id.Value == "Spare");
        await manager.DeleteCommand.ExecuteAsync(null);
        Assert.DoesNotContain(context.Model.Definitions.FrameSections, s => s.Id.Value == "Spare");
        Assert.DoesNotContain(manager.Rows, r => r.Name == "Spare");
    }

    [Fact]
    public async Task PatternsCasesAndCombinationsBuildOnEachOther()
    {
        var context = Open();
        string dead = context.Model.Definitions.LoadPatterns.Single().Id.Value;
        var pattern = new LoadPatternEditorViewModel(context, null, null);
        pattern.SelfWeight.Text = "1";
        Assert.Contains("already carries self-weight", pattern.Blocked);
        pattern.SelfWeight.Text = "0";
        await Commit(pattern);
        var set = new LoadSetEditorViewModel(context, null, null);
        Assert.NotNull(set.Blocked);
        set.Rows.Single(r => r.Name == "LIVE").Amount.Text = "3";
        await Commit(set);
        Assert.Equal(3000, context.Model.Definitions.LoadSets.Single().Rows.Single().Value);

        var load = new LoadCaseEditorViewModel(context, null, null);
        foreach (var row in load.Rows) row.Amount.Text = row.Name == dead ? "1" : "0.5";
        load.Stiffness.Selected = load.Stiffness.Options[1];
        Assert.Equal("Define the P-Delta options first.", load.Blocked);
        load.Stiffness.Selected = load.Stiffness.Options[0];
        await Commit(load);
        var combination = new CombinationEditorViewModel(context, null, null);
        combination.Name.Text = "ULS";
        combination.Rows.Single().Amount.Text = "1.35";
        await Commit(combination);
        var envelope = new CombinationEditorViewModel(context, null, null);
        envelope.Kind.Selected = envelope.Kind.Options[1];
        envelope.Rows.Single(r => r.Nested).Amount.Text = "1";
        await Commit(envelope);
        Assert.Equal([new CombinationTerm("ULS", 1, true)], context.Model.Definitions.Combinations.Single(c => c.Kind == CombinationKind.Envelope).Terms.ToArray());

        // ULS may not use the envelope that uses it.
        var loop = new CombinationEditorViewModel(context, "ULS", "ULS");
        loop.Rows.Single(r => r.Nested).Amount.Text = "1";
        Assert.False(await loop.Commit());
        Assert.True(loop.Failed);
        loop.Dispose();

        var rename = new LoadPatternEditorViewModel(context, "LIVE", "LIVE");
        rename.Name.Text = "Office";
        await Commit(rename);
        Assert.Contains(context.Model.Definitions.Cases.Single().Loads.OfType<PatternCaseLoad>(), l => l.Pattern.Value == "LIVE");
        Assert.Equal("Office", context.Model.WithNames().Definitions.LoadSets.Single().Rows.Single().Pattern.Value);
    }

    [Fact]
    public async Task ModalCaseNeedsNoLoadsAndKeepsItsOtherOptions()
    {
        var context = Open();
        var form = new LoadCaseEditorViewModel(context, null, null);
        form.Kind.Selected = form.Kind.Options[1];
        form.Reset();
        Assert.False(form.IsModal);
        Assert.False(form.Modes.IsEnabled);
        form.Name.Text = "MODAL";
        Assert.NotNull(form.Blocked);
        form.Kind.Selected = form.Kind.Options[1];
        Assert.Null(form.Blocked);
        form.Modes.Text = "2.5";
        Assert.NotNull(form.Blocked);
        form.Modes.Text = "12";
        await Commit(form);
        var made = context.Model.Definitions.Cases.Single();
        Assert.Empty(made.Loads);
        Assert.Equal(new ModalOptions(12), made.Options);
        context.Session.Execute(new DefineLoadCase(made with { Options = new ModalOptions(12, 8, Tolerance: 1e-7) }));
        Assert.Null(LoadCaseEditorViewModel.Refuse(context.Model, "MODAL"));
        var again = new LoadCaseEditorViewModel(context, "MODAL", "MODAL");
        Assert.True(again.IsModal);
        again.Modes.Text = "4";
        await Commit(again);
        Assert.Equal(new ModalOptions(4, 4, Tolerance: 1e-7), context.Model.Definitions.Cases.Single().Options);
        context.Session.Execute(new DefineLoadCase(made with { Options = new ModalOptions(4, Method: ModalMethod.Ritz) }));
        Assert.NotNull(LoadCaseEditorViewModel.Refuse(context.Model, "MODAL"));
    }

    [Fact]
    public async Task DiaphragmLoadEditsOnlyItsOwnStoryAndPattern()
    {
        var context = new FormContext(new Session(BuildingTemplate.Create([6], [4], 2, 3)), new(new WeakReferenceMessenger()), new());
        context.Session.Execute([new DefineDiaphragm(new("D1", DiaphragmRigidity.Rigid)), new DefineLoadPattern(new(new("WIND"), LoadPatternType.Wind, 0))]);
        using (var early = new DiaphragmLoadViewModel(context)) Assert.Empty(early.Story.Options);
        // Joints join a new diaphragm together, though its first joint alone would not be valid.
        context.Selection.Set(context.Model.Points.Where(p => p.Position.Z > 0).Select(p => p.Id));
        var joints = new PointDiaphragmViewModel(context);
        joints.Diaphragm.Selected = joints.Diaphragm.Options.Single(o => Equals(o.Value, "D1"));
        await Commit(joints);
        var one = new AssignPointDiaphragm(context.Model.Points.First(p => p.Diaphragm == null).Id, "Lonely");
        var kept = context.Model;
        Assert.Throws<InvalidDataException>(() => context.Session.Execute(one));
        Assert.Same(kept, context.Model);
        using var form = new DiaphragmLoadViewModel(context);
        form.Pattern.Selected = form.Pattern.Options.Single(o => o.Text.StartsWith("WIND"));
        Assert.Equal("Enter a force or moment.", form.Blocked);
        form.ForceX.Text = "12.5";
        Assert.False(form.X.IsEnabled);
        Assert.True(await form.Commit(), form.Message);
        form.Story.Selected = form.Story.Options[1];
        Assert.Equal("None.", form.Current);
        form.Point.Selected = form.Point.Options[2];
        form.X.Text = "3";
        form.Y.Text = "2";
        Assert.True(await form.Commit(), form.Message);
        Assert.Contains("12.5", form.Current);
        var loads = context.Model.Loads!.Diaphragm;
        Assert.Equal(2, loads.Length);
        Assert.Equal((12500, DiaphragmLoadPoint.CentreOfMass, 0), (loads[0].FX, loads[0].Point, loads[0].X));
        Assert.Equal((DiaphragmLoadPoint.User, 3, 2), (loads[1].Point, loads[1].X, loads[1].Y));
        form.Mode.Selected = form.Mode.Options[2];
        Assert.Null(form.Blocked);
        Assert.True(await form.Commit(), form.Message);
        Assert.Equal(loads[0], Assert.Single(context.Model.Loads!.Diaphragm));
    }

    [Fact]
    public async Task MassSourceAndPDeltaKeepOnlyWhatApplies()
    {
        var context = Open();
        await Commit(new LoadPatternEditorViewModel(context, null, null));
        var mass = new MassSourceViewModel(context);
        Assert.Equal("LIVE", Assert.Single(mass.Rows).Name);
        mass.Rows[0].Amount.Text = "0.3";
        await Commit(mass);
        Assert.Equal(0.3, context.Model.Definitions.MassSource.Loads.Single().Factor);
        mass = new MassSourceViewModel(context);
        mass.Rows[0].Amount.Text = "";
        await Commit(mass);
        Assert.True(context.Model.Definitions.MassSource.Loads.IsDefault);

        var delta = new PDeltaViewModel(context);
        Assert.False(delta.Rows[0].Amount.IsEnabled);
        delta.Method.Selected = delta.Method.Options[2];
        Assert.NotNull(delta.Blocked);
        delta.Rows[0].Amount.Text = "1.35";
        await Commit(delta);
        Assert.Equal(PDeltaMethod.IterativeLoads, context.Model.Definitions.PDelta!.Method);
    }

    [Fact]
    public async Task MeshSettingsTurnTheMeshOnAndOff()
    {
        var context = Open();
        var form = new MeshSettingsViewModel(context);
        Assert.False(form.MaximumSize.IsEnabled);
        form.Automatic.IsChecked = true;
        form.MaximumSize.Text = "0.001";
        Assert.NotNull(form.Blocked);
        context.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "N, mm");
        form.MaximumSize.Text = "750";
        await Commit(form);
        Assert.Equal(0.75, context.Model.Definitions.Mesh!.MaximumSize);
        string on = MeshSummary.Describe(context.Model);
        Assert.Contains("Largest element size: 0.75 m", on);
        Assert.Contains("Frame elements:", on);

        form = new MeshSettingsViewModel(context);
        form.Automatic.IsChecked = false;
        await Commit(form);
        Assert.Null(context.Model.Definitions.Mesh);
        Assert.StartsWith("The automatic mesh is off.", MeshSummary.Describe(context.Model));
        context.Session.Undo();
        Assert.Equal(0.75, context.Model.Definitions.Mesh!.MaximumSize);
    }

    [Fact]
    public void ACaseTheEditorCannotHoldIsRefused()
    {
        var context = Open();
        context.Session.Execute(new DefineLoadCase(new("Modes", new(), [], new ModalOptions(6, Method: ModalMethod.Ritz))));
        using var manager = new DefinitionManagerViewModel(context, DefinitionFamilies.LoadCases);
        bool opened = false;
        manager.FormRequested += _ => opened = true;
        manager.ModifyCommand.Execute(null);
        Assert.False(opened);
        Assert.Contains("eigenvector", manager.Message);
        manager.AddCommand.Execute(null);
        Assert.True(opened);
    }

    [Fact]
    public async Task StoryTableMovesJointsRenamesAndAddsInOneStep()
    {
        var context = Open();
        var before = context.Model;
        using (var idle = new StoriesViewModel(context))
        {
            Assert.True(await idle.Commit());
            Assert.Same(before, context.Model);
        }
        var form = new StoriesViewModel(context);
        var top = form.Rows[0];
        double oldTop = before.Definitions.Stories.Max(s => s.Elevation);
        double lowest = before.Definitions.Stories.Min(s => s.Elevation);
        top.Height.Text = "4.5";
        top.Name.Text = "Roof";
        top.Master.IsChecked = true;
        form.AddCommand.Execute(null);
        Assert.Equal("4.5", form.Rows[0].Height.Text);
        form.Rows[0].Similar.Selected = form.Rows[0].Similar.Options.Single(o => Equals(o.Value, top.Own!.Id));
        await Commit(form);
        var stories = context.Model.Definitions.Stories.OrderBy(s => s.Elevation).ToArray();
        Assert.Equal([lowest, lowest + 4.5, lowest + 9], stories.Select(s => s.Elevation));
        Assert.Equal(("Roof", top.Own!.Id, (StoryId?)top.Own.Id), (context.Model.Definitions.NameOf(stories[1].Id), stories[1].Id, stories[2].SimilarTo));
        Assert.All(before.Points.Zip(context.Model.Points), p =>
            Assert.Equal(p.First.Position.Z == oldTop ? lowest + 4.5 : p.First.Position.Z, p.Second.Position.Z));
        context.Session.Undo();
        Assert.Same(before, context.Model);
    }

    [Fact]
    public async Task StoryWithObjectsCannotBeRemoved()
    {
        var context = Open();
        var before = context.Model;
        using var form = new StoriesViewModel(context);
        form.RemoveCommand.Execute(form.Rows[0]);
        Assert.False(await form.Commit());
        Assert.True(form.Failed);
        Assert.Same(before, context.Model);
        form.Reset();
        Assert.Equal(before.Definitions.Stories.Length, form.Rows.Length);
        Assert.Null(form.Blocked);
    }

    [Fact]
    public async Task GridEditorKeepsHiddenLinesAndRejectsHalfRows()
    {
        var context = Open();
        var grid = context.Model.Definitions.Grids[0];
        var hidden = grid with { Lines = [.. grid.Lines.Select((l, i) => i == 0 ? l with { Visible = false } : l)] };
        context.Session.Execute(new DefineGridSystem(hidden));
        var form = new GridEditorViewModel(context, grid.Name, grid.Name);
        form.AddXCommand.Execute(null);
        var row = form.XLines[^1];
        row.Label.Text = "Z";
        Assert.Contains("label and an ordinate", form.Blocked);
        row.Ordinate.Text = "9.5";
        form.Angle.Text = "57";
        await Commit(form);
        var after = context.Model.Definitions.Grids.Single();
        Assert.Equal(57, after.RotationDegrees);
        Assert.Equal(hidden.Lines.Append(new GridLine("Z", GridAxis.X, 9.5)).OrderBy(l => l.Axis).ThenBy(l => l.Ordinate),
            after.Lines.OrderBy(l => l.Axis).ThenBy(l => l.Ordinate));
    }

    [Fact]
    public void ColoursFollowTheModeAndTheDisplayColour()
    {
        var context = Open();
        Assert.Equal(["Beam", "Column", "Floor"], new ObjectColors(context.Model, ColorMode.ObjectType).Legend.Select(x => x.Name));
        var beam = context.Model.Definitions.FrameSections.Single(s => s.Id.Value == "B300x500");
        context.Session.Execute(new DefineFrameSection(beam with { Color = "#010203" }));
        var colors = new ObjectColors(context.Model, ColorMode.Section);
        Assert.Equal(3, colors.Legend.Count);
        Assert.All(context.Model.Frames, f => Assert.Equal(f.Section == beam.Id, colors[f.Id].ToString() == "#FF010203"));
    }

    [Fact]
    public async Task EveryEditorSavesItsCopyUnchanged()
    {
        var context = Open();
        var d = context.Model.Definitions;
        var slab = new SlabSection(new("Plank"), d.Materials[0].Id, 0.2, ShellModelingType.Membrane) { Distribution = GravityDistribution.OneWay, Color = "#336699", Modifiers = new(F11: 0.5, Weight: 0) };
        var general = new GeneralSection(new("Tie"), d.Materials[0].Id, 0.01, 0.008, 0.007, 1e-5, 2e-5, 3e-5) { Modifiers = new(As2: 0.4) };
        context.Session.Execute([new DefineShellSection(slab), new DefineFrameSection(general), new DefineDiaphragm(new("Soft", DiaphragmRigidity.SemiRigid))]);
        await Commit(new ShellSectionEditorViewModel(context, "Plank", "Plank"));
        await Commit(new FrameSectionEditorViewModel(context, "Tie", "Tie"));
        await Commit(new DiaphragmViewModel(context, "Soft", "Soft"));
        Assert.Equal(slab, context.Model.Definitions.ShellSections.Single(s => s.Id == slab.Id));
        Assert.Equal(general, context.Model.Definitions.FrameSections.Single(s => s.Id == general.Id));
        Assert.Equal(DiaphragmRigidity.SemiRigid, context.Model.Definitions.Diaphragms.Single(x => x.Name == "Soft").Rigidity);
    }
}
