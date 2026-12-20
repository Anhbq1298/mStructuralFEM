using CommunityToolkit.Mvvm.Messaging;
using Structural.Application.Commands;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Desktop;
using Structural.Hosts.Viewport;
using Xunit;

namespace Architecture;

/// <summary>Form behaviour through the view models, without a window.</summary>
public sealed class FormChecks
{
    private static readonly LoadPatternId Dead = new("DEAD");

    // One 6 m by 4 m bay, 3 m high.
    private static FormContext Open(params Func<PhysicalModel, IEnumerable<IStructuralObject>>[] select)
    {
        var session = new Session(BuildingTemplate.Create([6], [4], 1, 3)) { LockAfterAnalysis = true };
        var context = new FormContext(session, new(new WeakReferenceMessenger()), new());
        context.Selection.Set(select.SelectMany(s => s(context.Model)).Select(o => o.Id));
        return context;
    }

    private static IEnumerable<IStructuralObject> Beams(PhysicalModel m) => m.Frames.Where(f => f.Label[0] == 'B');
    private static FrameObject[] BeamsOf(FormContext c) => [.. Beams(c.Model).Cast<FrameObject>()];

    [Fact]
    public async Task EveryFormWaitsForASelectionAndForTheLock()
    {
        foreach (var form in FormRegistry.All.Where(f => f.Menu.StartsWith("Assign/", StringComparison.Ordinal)))
        {
            var context = Open();
            using var model = form.ViewModel(context);
            Assert.False(model.CanCommit, form.Id);
            Assert.StartsWith("Select ", model.Blocked);
            Assert.False(await model.Commit());
            Assert.NotEmpty(model.Help);
            context.Selection.Set(context.Model.Points.Select(p => p.Id).Concat(context.Model.Frames.Select(f => f.Id)).Concat(context.Model.Areas.Select(a => a.Id)));
            Assert.DoesNotContain("Select joints", model.Blocked ?? "");
        }
        Assert.Equal(FormRegistry.All.Count, FormRegistry.All.Select(f => f.Id).Distinct().Count());
    }

    [Fact]
    public async Task MixedValuesStayUnlessEdited()
    {
        var context = Open(Beams);
        var beams = BeamsOf(context);
        context.Session.Execute(new AssignModifiers(beams[0].Id, new(Axial: 0.5, Iz: 0.7)));
        using var form = new FrameModifiersViewModel(context);
        Assert.True(form.Items[0].IsMixed);
        Assert.Equal("", form.Items[0].Text);
        Assert.False(form.Items[3].IsMixed);
        form.Items[3].Text = "0.1";
        Assert.True(await form.Commit());
        var after = BeamsOf(context);
        Assert.All(after, b => Assert.Equal(0.1, b.Factors!.Torsion));
        Assert.Equal((0.5, 0.7), (after[0].Factors!.Axial, after[0].Factors!.Iz));
        Assert.Equal((1d, 1d), (after[1].Factors!.Axial, after[1].Factors!.Iz));
        // One Apply is one undo step for all frames.
        context.Session.Undo();
        Assert.Null(BeamsOf(context)[1].Factors);
        Assert.Equal("1", form.Items[3].Text);
        context.Session.Redo();
        Assert.Equal("0.1", form.Items[3].Text);
    }

    [Fact]
    public async Task InvalidInputAndRejectedEditsChangeNothing()
    {
        var context = Open(Beams);
        var before = context.Model;
        using var form = new FrameOffsetsViewModel(context);
        foreach (var bad in new[] { "abc", "NaN", "-1", "" })
        {
            form.I.Text = bad;
            Assert.NotNull(form.I.Error);
            Assert.False(form.CanCommit);
        }
        // 5 m leaves 1 m of a 6 m beam but is longer than a 4 m beam, so no beam may change.
        form.I.Text = "5";
        Assert.Null(form.I.Error);
        Assert.False(await form.Commit());
        Assert.True(form.Failed);
        Assert.Contains("MS1502", form.Message);
        Assert.Equal("5", form.I.Text);
        Assert.Same(before, context.Model);
    }

    [Fact]
    public async Task UnitsChangeTheDisplayOnly()
    {
        var context = Open(Beams);
        using var form = new FrameDistributedLoadViewModel(context);
        var initial = context.Model;
        form.Kind.Selected = form.Kind.Options[1];
        form.Distances.Selected = form.Distances.Options[1];
        form.Uniform.Text = "8";
        form.Reset();
        Assert.Same(initial, context.Model);
        Assert.Equal("kN/m", form.Uniform.Unit);
        Assert.Null(form.Uniform.Value);
        Assert.Equal("kN/m", form.Rows[0].Value.Unit);
        form.Rows[0].Distance.Text = "1.1";
        Assert.NotNull(form.Rows[0].Distance.Error);
        form.Reset();
        form.Pattern.Selected = form.Pattern.Options.First(o => Equals(o.Value, Dead));
        form.Uniform.Text = "12";
        Assert.Equal("kN/m", form.Uniform.Unit);
        context.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "N, mm");
        Assert.Equal(("12", "N/mm"), (form.Uniform.Text, form.Uniform.Unit));
        context.Units.Current = UnitDisplayService.Sets.Single(s => s.Title == "N, m");
        Assert.Equal("12000", form.Uniform.Text);
        Assert.True(await form.Commit());
        Assert.All(context.Model.Loads!.FrameDistributed, l => Assert.Equal((12000d, 12000d), (l.Start, l.End)));
        Assert.Contains("12000 N/m, Gravity   on 4", form.Current);
    }

    [Fact]
    public async Task AnEditMadeElsewhereWinsOverTheSameDraftField()
    {
        var context = Open(Beams);
        using var form = new FrameOffsetsViewModel(context);
        form.I.Text = "0.2";
        form.J.Text = "0.3";
        context.Session.Execute([.. BeamsOf(context).Select(b => new AssignFrameSettings(b.Id, new(Offsets: new(I: 0.5))))]);
        Assert.True(form.Failed);
        Assert.Equal(("0.5", "0.3"), (form.I.Text, form.J.Text));
        Assert.True(await form.Commit());
        Assert.All(BeamsOf(context), b => Assert.Equal((0.5, 0.3), (b.Assignments!.Offsets.I, b.Assignments.Offsets.J)));
    }

    [Fact]
    public async Task SelectionChangesKeepTheDraft()
    {
        var context = Open(Beams);
        using var form = new FrameAxesViewModel(context);
        form.PlusCommand.Execute(null);
        Assert.Equal("90", form.Angle.Text);
        var one = BeamsOf(context)[0].Id;
        context.Selection.Set([one, context.Model.Points[0].Id]);
        Assert.Equal("90", form.Angle.Text);
        Assert.Equal("1 frames selected, 1 other objects not used here", form.Summary);
        Assert.True(await form.Commit());
        Assert.Equal(Math.PI / 2, context.Model.Frames.Single(f => f.Factors != null).Factors!.Angle, 1e-12);
        form.Angle.Text = "10";
        form.Reset();
        Assert.Equal("90", form.Angle.Text);
    }

    [Fact]
    public async Task RestraintsApplyOnlyTheChangedDirections()
    {
        var context = Open(m => m.Points);
        using var form = new RestraintsViewModel(context);
        Assert.Null(form.Translations[0].IsChecked);
        form.Rotations[2].IsChecked = true;
        Assert.True(await form.Commit());
        Assert.All(context.Model.Points, p => Assert.Equal(p.Position.Z == 0 ? Restraint.Fixed : Restraint.R3, p.Restraints));
        form.PinnedCommand.Execute(null);
        Assert.Equal(Restraint.U1 | Restraint.U2 | Restraint.U3, form.Draft);
        Assert.True(await form.Commit());
        Assert.All(context.Model.Points, p => Assert.Equal(form.Draft, p.Restraints));
    }

    [Fact]
    public async Task ReleasesKeepTheSpringAndRejectALooseFrame()
    {
        var context = Open(Beams);
        using var form = new FrameReleasesViewModel(context);
        Assert.False(form.Rows[5].SpringI.IsEnabled);
        form.MomentsICommand.Execute(null);
        Assert.True(form.Rows[5].SpringI.IsEnabled);
        form.Rows[5].SpringI.Text = "3";
        Assert.True(await form.Commit());
        var end = BeamsOf(context)[0].Assignments!.Releases;
        Assert.Equal((0d, 3000d, (double?)null), (end.I.M2, end.I.M3, end.J.M3));
        form.Rows[0].I.IsChecked = true;
        form.Rows[0].J.IsChecked = true;
        Assert.False(await form.Commit());
        Assert.Contains("MS1501", form.Message);
    }

    [Fact]
    public async Task VaryingLoadKeepsForceAndMomentForEachLength()
    {
        // 2 kN/m over the first metre, rising to 6 kN/m at 3 m. The rest of the beam is free.
        // Force 2*1 + (2+6)/2*2 = 10 kN. Moment about I: 2*1*0.5 + 2*2*2 + 4*2/2*(1+4/3) = 18.3333 kN m.
        var context = Open(Beams);
        using var form = new FrameDistributedLoadViewModel(context);
        form.Distances.Selected = form.Distances.Options[1];
        foreach (var ((at, load), row) in new[] { ("0", "2"), ("1", "2"), ("3", "6") }.Zip(form.Rows)) (row.Distance.Text, row.Value.Text) = (at, load);
        Assert.True(await form.Commit(), form.Message + form.Blocked);
        var points = context.Model.Points.ToDictionary(p => p.Id);
        foreach (var beam in BeamsOf(context))
        {
            double length = beam.Length(points);
            double force = 0;
            double moment = 0;
            foreach (var l in context.Model.Loads!.FrameDistributed.Where(l => l.Target == beam.Id))
            {
                double span = (l.To - l.From) * length;
                force += (l.Start + l.End) / 2 * span;
                moment += l.Start * span * (l.From * length + span / 2) + (l.End - l.Start) * span / 2 * (l.From * length + span * 2 / 3);
            }
            Assert.Equal(10000, force, 1e-6);
            Assert.Equal(55000 / 3d, moment, 1e-6);
        }
        form.Rows[2].Distance.Text = "4.5";
        Assert.Contains("shortest selected frame, 4 m", form.Blocked);
        form.Rows[2].Distance.Text = "0.5";
        Assert.Contains("increasing order", form.Blocked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FormAndCommandPlaceTheSameLoads(bool absolute)
    {
        var context = Open(Beams);
        var before = context.Model;
        using var line = new FrameDistributedLoadViewModel(context);
        using var point = new FrameConcentratedLoadViewModel(context);
        foreach (var form in new FrameLoadViewModelBase[] { line, point })
        {
            form.Distances.Selected = form.Distances.Options[absolute ? 1 : 0];
            (form.Rows[0].Distance.Text, form.Rows[0].Value.Text) = ("0.25", "2");
            // An empty row between two filled ones is skipped.
            (form.Rows[2].Distance.Text, form.Rows[2].Value.Text) = ("0.75", "6");
        }
        line.Uniform.Text = "1";
        Assert.True(await line.Commit(), line.Message + line.Blocked);
        Assert.True(await point.Commit(), point.Message + point.Blocked);
        var other = new Session(before);
        System.Collections.Immutable.ImmutableArray<ObjectId> beams = [.. BeamsOf(context).Select(b => b.Id)];
        var pattern = line.Pattern.Get<LoadPatternId>();
        other.Execute(new AssignFrameLoadProfile(beams, pattern, LoadEditMode.Replace, LoadDirection.Gravity, 1000, [new(0.25, 2000), new(0.75, 6000)], absolute));
        other.Execute(new AssignFrameLoadPoints(beams, pattern, LoadEditMode.Replace, LoadDirection.Gravity, [new(0.25, 2000), new(0.75, 6000)], absolute));
        Assert.Equal(other.Document.Loads!.ObjectLoads(), context.Model.Loads!.ObjectLoads());
        Assert.Equal((8, 8), (context.Model.Loads!.FrameDistributed.Length, context.Model.Loads.FrameConcentrated.Length));
        // Each Apply is one undo step.
        context.Session.Undo();
        Assert.Empty(context.Model.Loads!.FrameConcentrated);
        context.Session.Undo();
        Assert.Same(before, context.Model);
    }

    [Fact]
    public async Task StationsStayPerFrameUnlessEdited()
    {
        var context = Open(Beams);
        var beams = BeamsOf(context);
        context.Session.Execute(new AssignFrameSettings(beams[0].Id, new(Stations: new(5))));
        using var form = new FrameStationsViewModel(context);
        Assert.True(form.Mode.IsMixed && form.Count.IsMixed && !form.Count.IsEnabled);
        Assert.True(await form.Commit());
        Assert.Equal([5, null, null, null], BeamsOf(context).Select(b => b.Assignments?.Stations?.Count));
        form.Mode.Selected = form.Mode.Options[1];
        Assert.Equal("Enter the number of stations.", form.Blocked);
        foreach (string bad in new[] { "1", "2.5", "10002" })
        {
            form.Count.Text = bad;
            Assert.False(form.CanCommit, bad);
        }
        form.Count.Text = "10001";
        Assert.True(await form.Commit(), form.Message);
        Assert.All(BeamsOf(context), b => Assert.Equal(10001, b.Assignments!.Stations!.Count));
        form.Mode.Selected = form.Mode.Options[0];
        Assert.True(await form.Commit(), form.Message);
        Assert.All(BeamsOf(context), b => Assert.Null(b.Assignments));
        context.Session.Undo();
        Assert.Equal("10001", form.Count.Text);
        Assert.True(form.Count.IsEnabled);
    }

    [Fact]
    public async Task AddReplaceAndDeleteStayInTheirScope()
    {
        var context = Open(Beams, m => m.Areas);
        using var line = new FrameDistributedLoadViewModel(context);
        using var point = new FrameConcentratedLoadViewModel(context);
        (point.Rows[0].Distance.Text, point.Rows[0].Value.Text) = ("0.5", "8");
        Assert.True(await point.Commit());
        line.Uniform.Text = "1";
        Assert.True(await line.Commit());
        line.Mode.Selected = line.Mode.Options[0];
        Assert.True(await line.Commit());
        Assert.Equal(8, context.Model.Loads!.FrameDistributed.Length);
        line.Mode.Selected = line.Mode.Options[2];
        Assert.False(line.Uniform.IsEnabled);
        Assert.True(await line.Commit());
        Assert.Empty(context.Model.Loads!.FrameDistributed);
        Assert.Equal(4, context.Model.Loads.FrameConcentrated.Length);
        Assert.All(context.Model.Loads.FrameConcentrated, l => Assert.Equal(8000, l.Value));
        using var shell = new ShellUniformLoadViewModel(context);
        Assert.Equal("Enter a load.", shell.Blocked);
        shell.Value.Text = "1.5";
        Assert.True(await shell.Commit());
        Assert.Equal(1500, Assert.Single(context.Model.Loads!.AreaUniform).Value);
    }

    [Fact]
    public void DefinitionListsFollowTheModel()
    {
        var context = Open(m => m.Areas);
        using var form = new ShellLoadSetViewModel(context);
        Assert.Single(form.LoadSet.Options);
        context.Session.Execute(new DefineUniformLoadSet(new("Office", [new(Dead, 2500)])));
        form.LoadSet.Selected = form.LoadSet.Options.Single(o => o.Text == "Office");
        Assert.Equal("DEAD   2.5 kN/m\u00B2", form.Contents);
    }
}
