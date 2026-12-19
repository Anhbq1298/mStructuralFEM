using Structural.Analysis.Meshing;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Application.Sessions;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Text.Json;
using Xunit;

namespace Verification;

public sealed class LoadChecks
{
    private static readonly LoadPatternId Live = new("LIVE");
    private static readonly StoryId L1 = new("L01");

    private static PhysicalModel Bay()
    {
        var model = BuildingTemplate.Create([6], [4], 1, 3);
        return new DefineLoadPattern(new(Live, LoadPatternType.Live, 0)).Apply(model) with { Version = model.Version };
    }

    private static PhysicalModel Run(PhysicalModel model, params ImmutableArray<IModelCommand> commands)
    {
        var session = new Session(model);
        session.Execute(commands);
        var result = session.Document;
        session.Undo();
        Assert.Same(model, session.Document);
        return result;
    }

    private static FrameObject Beam(PhysicalModel m) => m.Frames.Single(f => f.Label == "B1");

    // Independent resultant: force and moment about the origin by 4-point Gauss integration in global axes.
    private static (V3 Force, V3 Moment) Resultant(PhysicalModel m)
    {
        var p = m.Points.ToDictionary(x => x.Id, x => x.Position);
        var force = new V3(0, 0, 0);
        var moment = new V3(0, 0, 0);
        void Add(V3 f, V3 at)
        {
            force += f;
            moment += at.Cross(f);
        }
        double[] x = [0.06943184420297371, 0.33000947820757187, 0.6699905217924281, 0.9305681557970262];
        double[] w = [0.17392742256872692, 0.3260725774312731, 0.3260725774312731, 0.17392742256872692];
        foreach (var l in m.Loads!.PointForces)
        {
            Add(l.Force, p[l.Target]);
            moment += l.Moment;
        }
        V3 Axis(FrameObject f, LoadDirection d)
        {
            var one = (p[f.J] - p[f.I]).Unit();
            bool column = Math.Abs(one.Z) > 0.999;
            var up = column ? new V3(1, 0, 0) : new V3(0, 0, 1);
            var two = (up - one * up.Dot(one)).Unit();
            var three = one.Cross(two);
            double a = f.Factors?.Angle ?? 0;
            return d switch
            {
                LoadDirection.GlobalX => new(1, 0, 0),
                LoadDirection.GlobalY => new(0, 1, 0),
                LoadDirection.GlobalZ => new(0, 0, 1),
                LoadDirection.Gravity => new(0, 0, -1),
                LoadDirection.Local1 => one,
                LoadDirection.Local2 => two * Math.Cos(a) + three * Math.Sin(a),
                _ => three * Math.Cos(a) - two * Math.Sin(a)
            };
        }
        foreach (var l in m.Loads.FrameConcentrated)
        {
            var f = m.Frames.Single(z => z.Id == l.Target);
            var v = Axis(f, l.Direction) * l.Value;
            if (l.Moment) moment += v;
            else Add(v, p[f.I] + (p[f.J] - p[f.I]) * l.Position);
        }
        foreach (var l in m.Loads.FrameDistributed)
        {
            var f = m.Frames.Single(z => z.Id == l.Target);
            var span = p[f.J] - p[f.I];
            for (int i = 0; i < 4; i++)
            {
                double s = l.From + (l.To - l.From) * x[i];
                var v = Axis(f, l.Direction) * ((l.Start + (l.End - l.Start) * x[i]) * w[i] * (l.To - l.From) * span.Length());
                if (l.Moment) moment += v;
                else Add(v, p[f.I] + span * s);
            }
        }
        foreach (var l in m.Loads.AreaUniform)
        {
            var a = m.Areas.Single(z => z.Id == l.Target);
            var c = a.Corners.Select(id => p[id]).ToArray();
            for (int i = 2; i < c.Length; i++)
            {
                var n = (c[i - 1] - c[0]).Cross(c[i] - c[0]);
                var direction = l.Direction switch
                {
                    LoadDirection.Gravity => new V3(0, 0, -1),
                    LoadDirection.GlobalX => new V3(1, 0, 0),
                    LoadDirection.GlobalY => new V3(0, 1, 0),
                    _ => n.Unit()
                };
                Add(direction * (l.Value * n.Length() / 2), (c[0] + c[i - 1] + c[i]) * (1d / 3));
            }
        }
        return (force, moment);
    }

    private static void Same((V3 Force, V3 Moment) a, (V3 Force, V3 Moment) b)
    {
        Assert.Equal(0, (a.Force - b.Force).Length(), 1e-8);
        Assert.Equal(0, (a.Moment - b.Moment).Length(), 1e-8);
    }

    private static PhysicalModel Loaded()
    {
        var model = Bay();
        var beam = Beam(model);
        model = model with { Frames = model.Frames.Replace(beam, beam with { Factors = new(Angle: 0.3) }) };
        var id = ImmutableArray.Create(beam.Id);
        var top = model.Points.First(p => p.Story == L1).Id;
        return Run(model,
            new AssignFrameDistributedLoad(id, Live, LoadEditMode.Add, LoadDirection.Gravity, 1000, 4000, 0.1, 0.8),
            new AssignFrameDistributedLoad(id, Live, LoadEditMode.Add, LoadDirection.Local3, 700, 700),
            new AssignFrameDistributedLoad(id, Live, LoadEditMode.Add, LoadDirection.Local1, 90, 50, Moment: true),
            new AssignFrameConcentratedLoad(id, Live, LoadEditMode.Add, LoadDirection.GlobalY, 5000, 0.5),
            new AssignFrameConcentratedLoad(id, Live, LoadEditMode.Add, LoadDirection.Local3, 800, 0.9, true),
            new AssignFrameConcentratedLoad(id, Live, LoadEditMode.Add, LoadDirection.Local1, 300, 1),
            new AssignPointForce([top], Live, LoadEditMode.Add, new(100, 200, -300), new(40, 50, 60)),
            new AssignAreaUniformLoad([model.Areas[0].Id], Live, LoadEditMode.Add, LoadDirection.Gravity, 2500),
            new AssignAreaUniformLoad([model.Areas[0].Id], Live, LoadEditMode.Add, LoadDirection.GlobalX, 30));
    }

    [Fact]
    public void EditingGeometryKeepsTheLoadResultant()
    {
        var model = Loaded();
        var before = Resultant(model);
        // Trapezoid over 0.7 of 6 m, plus the slab: hand values for the vertical force.
        // Local 3 starts at -Y for a beam along +X and turns down with the section angle.
        Assert.Equal(-(2500 * 0.7 * 6 + 2500 * 24 + 300 + 700 * 6 * Math.Sin(0.3)), before.Force.Z, 1e-8);
        var beam = Beam(model);
        var divided = Run(model, new DivideFrame(beam.Id, 4));
        Same(before, Resultant(divided));
        Assert.Equal(3, divided.Loads!.FrameConcentrated.Length);
        var parts = divided.Frames.Where(f => divided.Loads.FrameDistributed.Any(l => l.Target == f.Id)).Select(f => f.Id).ToImmutableArray();
        var joined = Run(divided, new JoinFrames(parts));
        Same(before, Resultant(joined));
        Assert.Equal(3, joined.Loads!.FrameDistributed.Length);
        Same(before, Resultant(Run(model, new ReverseFrame(beam.Id))));
        Same(before, Resultant(Run(model, new DivideArea(model.Areas[0].Id, 3, 2))));
        var split = Run(model, new SplitArea(model.Areas[0].Id, new(2, 0, 3), new(3, 4, 3)));
        Same(before, Resultant(split));
        Same(before, Resultant(Run(split, new MergeAreas(split.Areas[0].Id, split.Areas[1].Id))));
        Assert.Null(Run(Run(model, new DeleteMember(model.Areas[0].Id), new DeleteMember(beam.Id)),
            new AssignPointForce([model.Loads!.PointForces[0].Target], Live, LoadEditMode.Delete)).Loads);
    }

    [Theory]
    [InlineData(37, false)]
    [InlineData(90, false)]
    [InlineData(25, true)]
    public void CopiedLoadsTurnWithTheirObjects(double degrees, bool mirror)
    {
        var model = Loaded();
        var ids = model.Objects().Select(o => o.Id).ToImmutableArray();
        double a = degrees * Math.PI / 180;
        var line = new V3(Math.Cos(a), Math.Sin(a), 0);
        ReplicateCommand command = mirror ? new ReplicateMirror(ids, new(0, -9, 0), new V3(0, -9, 0) + line) : new ReplicateRadial(ids, new(-9, -9, 0), degrees, 1);
        var both = Run(model, command);
        var old = ids.ToHashSet();
        var copy = both with
        {
            Loads = both.Loads!.Rewrite(l => old.Contains(l.Target) ? [] : [l])
        };
        Assert.Equal(model.Loads!.PointForces.Length, copy.Loads!.PointForces.Length);
        var (force, moment) = Resultant(model);
        V3 Turn(V3 v) => mirror ? line * (2 * v.Dot(line)) - v + new V3(0, 0, 2 * v.Z)
            : new(v.X * line.X - v.Y * line.Y, v.X * line.Y + v.Y * line.X, v.Z);
        // Move the moment to the copied origin, which is where the old origin landed.
        var centre = mirror ? new V3(0, -9, 0) : new V3(-9, -9, 0);
        var origin = centre + Turn(centre * -1);
        var expectedForce = Turn(force);
        var expectedMoment = (mirror ? Turn(moment) * -1 : Turn(moment)) + origin.Cross(expectedForce);
        var (f, m) = Resultant(copy);
        Assert.Equal(0, (f - expectedForce).Length(), 1e-7);
        Assert.Equal(0, (m - expectedMoment).Length(), 1e-6);
    }

    [Fact]
    public void ReplaceAndDeleteStayInTheirScope()
    {
        var model = Run(Loaded(), new DefineLoadPattern(new(new("SDL"), LoadPatternType.SuperDead, 0)),
            new DefineUniformLoadSet(new("Office", [new(Live, 3000), new(new("SDL"), 1500)])));
        var beam = ImmutableArray.Create(Beam(model).Id);
        var slab = ImmutableArray.Create(model.Areas[0].Id);
        model = Run(model, new AssignFrameDistributedLoad(beam, new("SDL"), LoadEditMode.Add, Start: 5, End: 5), new AssignAreaLoadSet(slab, "Office"));
        var deleted = Run(model, new AssignFrameDistributedLoad(beam, Live, LoadEditMode.Delete)).Loads!;
        Assert.Equal(["SDL", "LIVE"], deleted.FrameDistributed.Select(l => l.Pattern.Value).OrderDescending());
        Assert.True(Assert.Single(deleted.FrameDistributed, l => l.Pattern == Live).Moment);
        Assert.Equal(3, deleted.FrameConcentrated.Length);
        var cleared = Run(model, new AssignAreaUniformLoad(slab, Live, LoadEditMode.Delete)).Loads!;
        Assert.Empty(cleared.AreaUniform);
        Assert.Single(cleared.AreaLoadSets);
        Assert.Equal(2, Run(model, new AssignAreaLoadSet(slab, null)).Loads!.AreaUniform.Length);
        var replaced = Run(model, new AssignAreaUniformLoad(slab, Live, LoadEditMode.Replace, LoadDirection.Gravity, 1)).Loads!;
        Assert.Equal(1, Assert.Single(replaced.AreaUniform).Value);
        var empty = new AssignPointDisplacement([model.Points[0].Id], Live, LoadEditMode.Delete);
        Assert.Contains("No matching load", Assert.Throws<InvalidDataException>(() => new Session(model).Execute(empty)).Message);
        Assert.Contains("is used by", Assert.Throws<InvalidDataException>(() => new Session(model).Execute(new DeleteDefinition(DefinitionKind.LoadPattern, "LIVE"))).Message);
        var renamed = Run(model, new RenameDefinition(DefinitionKind.LoadPattern, "LIVE", "Q"));
        Assert.DoesNotContain("LIVE", JsonSerializer.Serialize(renamed.WithNames()));
        Assert.Contains("not analysed yet", Assert.Throws<InvalidDataException>(() => Meshing.Build(model)).Message);
    }

    private static PhysicalModel Cases()
    {
        var model = Loaded();
        return Run(model with { Areas = [model.Areas[0] with { Diaphragm = "D1" }] },
            new DefineDiaphragm(new("D1")),
            new DefineLoadPattern(new(new("WX"), LoadPatternType.Wind, 0)),
            new AssignDiaphragmLoad("D1", L1, new("WX"), LoadEditMode.Add, 1000, 0, 50, DiaphragmLoadPoint.User, 3, 2),
            new AssignPointDisplacement([model.Points[0].Id], new("WX"), LoadEditMode.Add, new(0, 0, -0.01)),
            new DefineMassSource(new("M", true, true) { Loads = [new(Live, 0.3)] }),
            new DefineSpectrumFunction(new("EC8", [new(0, 1), new(0.5, 2.5), new(2, 0.6)])),
            new DefineLoadCase(new("Gravity", new(), [new PatternCaseLoad(new("DEAD"), 1), new PatternCaseLoad(Live, 1)], new LinearStaticOptions())),
            new DefineLoadCase(new("Wind", new(StiffnessSource.PresetPDelta), [new PatternCaseLoad(new("WX"), 1)], new LinearStaticOptions())),
            new DefineLoadCase(new("NL", new(), [new PatternCaseLoad(new("DEAD"), 1)], new NonlinearStaticOptions(GeometricNonlinearity.PDelta, 200, 50, 10, 40, 1e-4))),
            new DefineLoadCase(new("Push", new(), [new AccelerationCaseLoad(AccelerationDirection.UX, 1)],
                new NonlinearStaticOptions(GeometricNonlinearity.PDelta, 200, 50, 10, 40, 1e-4, "NL", new(model.Points[^1].Id, AccelerationDirection.UX, 0.2), 10))),
            new DefineLoadCase(new("Modes", new(StiffnessSource.EndOfCase, "NL"), [], new ModalOptions(12))),
            new DefineLoadCase(new("Buckling", new(), [new PatternCaseLoad(new("DEAD"), 1)], new BucklingOptions(4, 1e-6))),
            new DefineLoadCase(new("EX", new(), [], new ResponseSpectrumOptions("Modes", [new(AccelerationDirection.UX, "EC8", 1)], 0.05))),
            new DefineCombination(new("ULS", CombinationKind.LinearAdd, [new("Gravity", 1.35)])),
            new DefineCombination(new("All", CombinationKind.Envelope, [new("ULS", 1, true), new("EX", -1)])),
            new DefinePDelta(new(PDeltaMethod.IterativeLoads, 1e-4, [new(new("DEAD"), 1)])));
    }

    [Fact]
    public void EveryLoadAndCaseFieldSurvivesAFile()
    {
        var model = Cases();
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, model);
            Assert.Equal(JsonSerializer.Serialize(model), JsonSerializer.Serialize(NativeBuilding.ReadPhysical(path)));
            Assert.StartsWith("{\"Version\":3,", File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
        var renamed = Run(model, new RenameDefinition(DefinitionKind.LoadCase, "NL", "Start"), new RenameDefinition(DefinitionKind.Combination, "ULS", "U1"),
            new RenameDefinition(DefinitionKind.SpectrumFunction, "EC8", "S1"), new RenameDefinition(DefinitionKind.Diaphragm, "D1", "Deck"));
        Assert.Equal("NL", renamed.Definitions.Cases.Single(c => c.Name == "Modes").Stiffness.Case);
        Assert.Equal("D1", renamed.Loads!.Diaphragm[0].Diaphragm);
        renamed = renamed.WithNames();
        Assert.Equal("Start", renamed.Definitions.Cases.Single(c => c.Name == "Modes").Stiffness.Case);
        Assert.Equal("Deck", renamed.Loads!.Diaphragm[0].Diaphragm);
        Assert.Contains("is used by 2", Assert.Throws<InvalidDataException>(() => new Session(model).Execute(new DeleteDefinition(DefinitionKind.LoadCase, "NL"))).Message);
    }

    [Fact]
    public void InconsistentCasesAreRejected()
    {
        var model = Cases();
        void Rejected(IModelCommand command, string reason) =>
            Assert.Contains(reason, Assert.Throws<InvalidDataException>(() => new Session(model).Execute(command)).Message);
        var nonlinear = new NonlinearStaticOptions(GeometricNonlinearity.None, 1, 0, 1, 1, 1e-4);
        Rejected(new DefineLoadCase(new("X", new(StiffnessSource.EndOfCase, "Gravity"), [], new LinearStaticOptions())), "another nonlinear case");
        Rejected(new DefineLoadCase(new("X", new(), [], nonlinear with { ContinueFrom = "Gravity" })), "Choose a nonlinear case");
        Rejected(new DefineLoadCase(new("NL", new(), [], nonlinear with { ContinueFrom = "Push" })), "loop");
        Rejected(new DefineLoadCase(new("X", new(), [], new ResponseSpectrumOptions("Gravity", [new(AccelerationDirection.UX, "EC8", 1)], 0.05))), "modal case");
        Rejected(new DefineCombination(new("ULS", CombinationKind.LinearAdd, [new("All", 1, true)])), "loop");
        Rejected(new DefineMassSource(new("M") { Loads = [new(new("DEAD"), 1)] }), "already counts");
        Rejected(new AssignDiaphragmLoad("D1", new("Base"), Live, LoadEditMode.Add, 1), "no joint of this diaphragm");
        Rejected(new DefineShellSection(new SlabSection(new("Slab 150"), new("Concrete"), 0.15) { Distribution = GravityDistribution.OneWay }), "membrane");
    }

    [Fact]
    public void ConfirmedLoadRecordsRoundTripAndTheRestAreReported()
    {
        var model = Run(Cases(), new DefineUniformLoadSet(new("Office", [new(Live, 3000)])));
        model = Run(model, new AssignAreaLoadSet([model.Areas[0].Id], "Office"),
            new AssignFrameDistributedLoad([Beam(model).Id], Live, LoadEditMode.Add, Start: 1200, End: 1200));
        var export = E2kExporter.Export(model, E2kUnits.KilonewtonMillimetre);
        var import = E2kImporter.Import(export.Text.Split('\n'));
        Assert.Empty(import.Report.Items);
        Assert.Equal(export.Report.Counts, import.Report.Counts);
        var copy = import.Model;
        Assert.Equal(1200, Assert.Single(copy.Loads!.FrameDistributed).Start, 1e-9);
        Assert.Equal(2500, Assert.Single(copy.Loads.AreaUniform).Value, 1e-9);
        Assert.Equal("Office", Assert.Single(copy.Loads.AreaLoadSets).LoadSet);
        Assert.Equal(3000, copy.Definitions.LoadSets[0].Rows[0].Value, 1e-9);
        Assert.Equal(0.3, copy.Definitions.MassSource.Loads[0].Factor);
        Assert.Equal(StiffnessSource.PresetPDelta, copy.Definitions.Cases.Single(c => c.Name != "Gravity").Stiffness.Source);
        Assert.Equal(1.35, Assert.Single(copy.Definitions.Combinations).Terms[0].Factor);
        // 3 partial or local distributed, 3 concentrated, 1 force, 1 movement, 1 lateral area load.
        Assert.Equal(9, export.Report.Items.Count(i => i.Kind == "Load"));
        Assert.Equal(5, export.Report.Items.Count(i => i.Kind == "Load case"));
        Assert.Equal("All", Assert.Single(export.Report.Items, i => i.Kind == "Combination").Item);
        Assert.Single(export.Report.Items, i => i.Kind == "Diaphragm load");
        Assert.Equal(1e-4, copy.Definitions.PDelta!.Tolerance);
    }
}
