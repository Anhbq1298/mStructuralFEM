using CommunityToolkit.Mvvm.Messaging;
using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using Structural.Hosts.Desktop;
using Xunit;

namespace Architecture;

/// <summary>Geometry, replicate, drawing and selection forms, without a window.</summary>
public sealed class EditFormChecks
{
    private static FormContext Open(Func<PhysicalModel, IEnumerable<IStructuralObject>> select)
    {
        var context = new FormContext(new Session(BuildingTemplate.Create([6], [4], 1, 3)), new(new WeakReferenceMessenger()), new());
        context.Selection.Set(select(context.Model).Select(o => o.Id));
        return context;
    }

    private static async Task Commit(DialogViewModelBase form) => Assert.True(await form.Commit(), form.Blocked + form.Message);

    [Fact]
    public async Task DivideReportsTheChangeAndUndoesInOneStep()
    {
        var context = Open(m => m.Frames.Where(f => f.Label[0] == 'B'));
        var before = context.Model;
        using var form = new DivideFramesViewModel(context);
        form.Parts.Text = "2.5";
        Assert.False(form.CanCommit);
        form.Parts.Text = "3";
        await Commit(form);
        Assert.Equal(before.Frames.Length + 8, context.Model.Frames.Length);
        Assert.Contains("+8 joints, +8 frames", form.Message);
        context.Session.Undo();
        Assert.Same(before, context.Model);
    }

    [Fact]
    public async Task ReplicateSaysHowManyCopiesWereLeftOut()
    {
        var context = Open(m => m.Objects());
        using var form = new ReplicateLinearViewModel(context);
        form.DX.Text = "6";
        await Commit(form);
        // The new bay adds 2 columns, 3 beams, 4 joints and 1 slab. The 2 columns, 1 beam and 4 joints on the shared line exist already.
        Assert.Equal((8 + 4, 8 + 5, 2), (context.Model.Points.Length, context.Model.Frames.Length, context.Model.Areas.Length));
        Assert.Contains("7 copies were left out", form.Message);
        Assert.False(await form.Commit());
        Assert.Contains("existing object", form.Message);
    }

    [Fact]
    public async Task AlignNeedsThreeJointsForALine()
    {
        var context = Open(m => m.Points.Take(2));
        using var form = new AlignJointsViewModel(context);
        form.Target.Selected = form.Target.Options[2];
        Assert.False(form.Value.IsEnabled);
        Assert.Contains("three joints", form.Blocked);
    }

    [Fact]
    public async Task SelectionFormsWorkOnALockedModelAndChangeNothing()
    {
        var context = Open(_ => []);
        var before = context.Model;
        using var form = new SelectObjectsViewModel(context);
        form.Section.Selected = form.Section.Options.Single(o => o.Text == "C400x400");
        await Commit(form);
        Assert.Equal(4, context.Selection.Ids.Length);
        form.Section.Selected = form.Section.Options.Single(o => o.Text == "Slab 150");
        form.Extend.IsChecked = true;
        await Commit(form);
        Assert.Equal("1 objects match. 5 are selected.", form.Message);
        Assert.Same(before, context.Model);
    }

    [Fact]
    public async Task QuickDrawFollowsTheKindOfObject()
    {
        var context = Open(_ => []);
        context.Session.Execute([.. context.Model.Areas.Select(a => new DeleteMember(a.Id))]);
        using var form = new DrawOnGridViewModel(context);
        Assert.NotNull(form.Blocked);
        form.Kind.Selected = form.Kind.Options.Single(o => Equals(o.Value, GridDrawing.Floors));
        form.Section.Selected = form.Section.Options.Single(o => o.Text == "Slab 150");
        await Commit(form);
        Assert.Single(context.Model.Areas);
    }

    [Fact]
    public async Task GroupsAreAddedAndRemovedWithoutTouchingOthers()
    {
        var context = Open(m => m.Frames);
        context.Session.Execute([new DefineGroup(new("One")), new DefineGroup(new("Two")), new AssignGroups(context.Model.Frames[0].Id, ["Two"])]);
        using var form = new AssignGroupViewModel(context);
        form.Group.Selected = form.Group.Options.Single(o => o.Text == "One");
        await Commit(form);
        Assert.All(context.Model.Frames, f => Assert.Contains("One", f.Groups));
        form.Action.Selected = form.Action.Options[1];
        await Commit(form);
        Assert.Equal(["Two"], context.Model.Frames[0].Groups.ToArray());
    }

    [Fact]
    public async Task EveryEditFormRunsOnASuitableSelection()
    {
        async Task Run(Func<PhysicalModel, IEnumerable<IStructuralObject>> select, Func<FormContext, DialogViewModelBase> make)
        {
            using var form = make(Open(select));
            Assert.True(await form.Commit(), form.GetType().Name + ": " + form.Blocked + form.Message);
        }
        static IEnumerable<IStructuralObject> Top(PhysicalModel m) => m.Points.Where(p => p.Position.Z > 0);
        static IEnumerable<IStructuralObject> Beam(PhysicalModel m) => m.Frames.Where(f => f.Label[0] == 'B').Take(1);
        await Run(Top, c => With(new ExtrudeJointsViewModel(c), f => (f.DX.Text, f.DZ.Text) = ("2", "0")));
        await Run(Beam, c => new ReverseFramesViewModel(c));
        await Run(Beam, c => With(new ExtrudeFramesViewModel(c), f => (f.DZ.Text, f.Section.Selected) = ("-3", f.Section.Options[0])));
        await Run(m => m.Areas, c => new DivideShellsViewModel(c));
        await Run(m => m.Areas, c => new ReplicateRadialViewModel(c));
        await Run(m => m.Areas, c => new ReplicateMirrorViewModel(c));
    }

    private static T With<T>(T form, Action<T> fill)
    {
        fill(form);
        return form;
    }

    [Fact]
    public async Task CoordinatesChangeOnlyTheEditedAxis()
    {
        var context = Open(m => m.Points.Where(p => p.Position is { X: 6, Z: 3 }));
        using var form = new JointCoordinatesViewModel(context);
        Assert.True(form.Coordinates[1].IsMixed);
        form.Coordinates[0].Text = "7";
        await Commit(form);
        Assert.Equal([0d, 4], context.Model.Points.Where(p => p.Position is { X: 7, Z: 3 }).Select(p => p.Position.Y).Order());
    }

    [Fact]
    public async Task CornersSplitsAndOpeningsWorkFromTheirForms()
    {
        var context = Open(m => m.Areas);
        using (var corners = new ShellCornersViewModel(context))
        {
            // Pulls the middle of the first edge inward, which makes the outline concave.
            Assert.Equal("3", corners.Place[2].Text);
            corners.Place[corners.Place[0].Text == "3" ? 1 : 0].Text = "2";
            await Commit(corners);
        }
        Assert.Equal(5, context.Model.Areas[0].Corners.Length);
        context.Session.Undo();
        using (var opening = new CutOpeningViewModel(context)) await Commit(opening);
        Assert.Equal(2, context.Model.Areas.Length);
        context.Session.Undo();
        using var split = new SplitShellsViewModel(context);
        Assert.NotNull(split.Blocked);
        (split.First[0].Text, split.First[2].Text) = ("2", "3");
        (split.Second[0].Text, split.Second[1].Text, split.Second[2].Text) = ("2", "4", "3");
        await Commit(split);
        Assert.Equal(2, context.Model.Areas.Length);
    }

    [Fact]
    public async Task SpringsMassAndSettlementRoundTripThroughTheirForms()
    {
        var context = Open(m => m.Points.Where(p => p.Restraints == Restraint.Fixed).Take(1));
        context.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "kN, m");
        PointObject Joint() => context.Model.Points.Single(p => p.Id == context.Selection.Ids[0]);
        using var springs = new JointSpringsViewModel(context);
        springs.Translations[2].Text = "25000";
        await Commit(springs);
        Assert.Equal(new PointSprings(KZ: 25e6), Joint().Springs);
        springs.Translations[2].Text = "0";
        await Commit(springs);
        Assert.Null(Joint().Springs);
        using var mass = new JointMassViewModel(context);
        mass.Translations[0].Text = "1200";
        await Commit(mass);
        Assert.Equal(1200, Joint().Mass!.MX);
        using var move = new PointDisplacementViewModel(context);
        move.Translations[2].Text = "-0.01";
        await Commit(move);
        Assert.Equal(-0.01, context.Model.Loads!.PointDisplacements.Single().Translation.Z);
        context.Selection.Set(context.Model.Points.Where(p => p.Restraints == Restraint.Free).Take(1).Select(p => p.Id));
        Assert.Contains("Restrain it first", move.Blocked);
    }
}
