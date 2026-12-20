using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Commands;
using Structural.Application.Interop;
using Structural.Application.Results;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Domain;
using System.Collections.Immutable;
using Xunit;

namespace Verification;

/// <summary>Cases and combinations that a model defines, against hand sums and separate runs.</summary>
public sealed class CaseRunChecks
{
    private const string Dead = "DeadCase";
    private const string Push = "PushCase";

    /// <summary>Counts how often the solver is asked, so one call per run can be proved.</summary>
    private sealed class CountingSolver : IBuildingSolver
    {
        private readonly BuildingAnalysis inner = new();
        public int Calls { get; private set; }
        public BuildingResult Solve(Building building, AnalysisRequest request, CancellationToken token = default) => inner.Solve(building, request, token);

        public ImmutableArray<BuildingResult> SolveAll(Building building, ImmutableArray<AnalysisRequest> requests, CancellationToken token = default)
        {
            Calls++;
            return inner.SolveAll(building, requests, token);
        }
    }

    private static LoadCaseDefinition Case(string name, string pattern, double factor = 1, ICaseOptions? options = null) =>
        new(name, new(), [new PatternCaseLoad(new(pattern), factor)], options ?? new LinearStaticOptions());

    private static Session Model()
    {
        var model = BuildingText.ParsePhysical(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
        var session = new Session(model);
        string dead = model.GravityPattern.Value;
        double top = model.Points.Max(p => p.Position.Z);
        var roof = model.Points.First(p => p.Position.Z == top).Id;
        session.Execute([
            new DefineLoadPattern(new(new("PUSH"), LoadPatternType.Other, 0)),
            new AssignPointForce([roof], new("PUSH"), LoadEditMode.Replace, new(10000, 0, 0), default),
            new DefineLoadCase(Case(Dead, dead)),
            new DefineLoadCase(Case(Push, "PUSH", 2)),
            new DefineLoadCase(Case(Push + "2", "PUSH")),
            new DefineLoadCase(new("Shapes", new(), [], new ModalOptions(4))),
            new DefineLoadCase(new("Later", new(), [new PatternCaseLoad(new("PUSH"), 1)], new BucklingOptions(1, 1e-6))),
            new DefineCombination(new("ULS", CombinationKind.LinearAdd, [new(Dead, 1.35), new(Push, 1.5)])),
            new DefineCombination(new("Sway", CombinationKind.Envelope, [new(Push, 1), new(Push + "2", -1)])),
            new DefineCombination(new("All", CombinationKind.LinearAdd, [new(Dead, -1), new("Sway", -2, true)])),
            new DefineCombination(new("Needs", CombinationKind.LinearAdd, [new("Later", 1)]))
        ]);
        return session;
    }

    [Fact]
    public async Task CombinationsFollowHandSums()
    {
        var model = Model().Document;
        var session = new Session(model);
        var solver = new CountingSolver();
        var run = (await session.AnalyzeAllAsync(solver))!.Run;
        Assert.Equal(1, solver.Calls);
        Assert.Equal([Dead, Push, Push + "2", "Shapes"], run.Cases.Select(c => c.Name).Order());
        Assert.Contains("Later", Assert.Single(run.Skipped).Reason);
        Assert.DoesNotContain(run.Sources, s => s.Name == "Needs");
        Assert.Contains("Later", Assert.Throws<NotSupportedException>(() => run.Read(new("Needs", true), r => r.Base)).Message);

        double weight = run.Cases.Single(c => c.Name == Dead).Result.WeightN;
        var uls = run.Read(new("ULS", true), r => r.Base);
        Assert.True(uls.IsSingle);
        Assert.Equal(-1.5 * 2 * 10000, uls.Lower[0], 1e-5);
        Assert.Equal(1.35 * weight, uls.Lower[2], 1e-5);
        // The base reacts with -20 kN, and with -10 kN times -1.
        var sway = run.Read(new("Sway", true), r => r.Base);
        Assert.Equal(-20000, sway.Lower[0], 1e-5);
        Assert.Equal(10000, sway.Upper[0], 1e-5);
        // A factor of -2 swaps the two ends.
        var all = run.Read(new("All", true), r => r.Base);
        Assert.Equal(-20000, all.Lower[0], 1e-5);
        Assert.Equal(40000, all.Upper[0], 1e-5);
        Assert.Equal(-weight, all.Lower[2], 1e-5);
    }

    [Fact]
    public async Task OneRunEqualsSeparateRuns()
    {
        var session = Model();
        var solver = new BuildingAnalysis();
        var run = (await session.AnalyzeAllAsync(solver))!.Run;
        foreach (var item in run.Cases)
        {
            var alone = (await session.AnalyzeAsync(solver, item.Name))!.Study.Result;
            Assert.Equal(alone.U.AsEnumerable(), item.Result.U);
            Assert.Equal(alone.Store.Frames.AsEnumerable(), item.Result.Store.Frames);
            Assert.Equal(alone.Modes.Select(m => m.Period), item.Result.Modes.Select(m => m.Period));
        }
        var shapes = run.Cases.Single(c => c.Name == "Shapes");
        Assert.Equal(4, shapes.Result.Modes.Length);
        Assert.False(shapes.IsStatic);
        var study = (await session.AnalyzeAsync(solver, 4, false))!.Study.Result;
        Assert.Equal(study.Modes[0].Period, shapes.Result.Modes[0].Period, 1e-12);
    }

    [Fact]
    public async Task PresetPDeltaFollowsItsMethod()
    {
        var session = Model();
        var solver = new BuildingAnalysis();
        var push = session.Document.Definitions.Cases.Single(c => c.Name == Push);
        session.Execute(new DefineLoadCase(push with { Stiffness = new(StiffnessSource.PresetPDelta) }));
        Assert.Contains("does not define", (await Assert.ThrowsAsync<NotSupportedException>(() => session.AnalyzeAsync(solver, Push))).Message);

        session.Execute(new DefinePDelta(new(PDeltaMethod.IterativeLoads, 1e-4, [new(session.Document.GravityPattern, 1)])));
        var loaded = (await session.AnalyzeAsync(solver, Push))!.Study;
        Assert.True(loaded.LoadPDelta);
        // The base shear stays, and the preload itself adds no load to the case.
        Assert.Equal(-20000, loaded.Result.Base[0], 1e-5);
        Assert.Equal(0, loaded.Result.Base[2], 1e-5);
        double iterative = loaded.Result.U.Max();
        // The automatic mesh resolves its own weight and mass, and has shells that carry load.
        session.Execute(new DefineMesh(new(10)));
        var meshed = (await session.AnalyzeAsync(solver, Push))!.Study;
        Assert.NotEmpty(meshed.Model.Quads);
        Assert.Equal(-20000, meshed.Result.Base[0], 1e-5);
        session.Undo();

        session.Execute(new DefinePDelta(new(PDeltaMethod.None, 1e-4, [])));
        double plain = (await session.AnalyzeAsync(solver, Push))!.Study.Result.U.Max();
        session.Execute(new DefinePDelta(new(PDeltaMethod.NonIterativeMass, 1e-4, [])));
        var study = (await session.AnalyzeAsync(solver, Push))!.Study;
        Assert.True(study.StoryPDelta);
        // Both methods see nearly the same small effect.
        Assert.InRange((iterative / plain - 1) / (study.Result.U.Max() / plain - 1), 0.5, 2);
        double softened = study.Result.U.Max();
        // The frame is stiff and light, so the story weight softens it only a little.
        Assert.InRange(softened / plain, 1.00001, 1.01);
        // The same stiffness with the same joint load, asked for directly.
        var direct = study.Model.Patterns.Single(p => p.Pattern.Value == "PUSH").Joints.Select(l => l with { Fx = 2 * l.Fx }).ToImmutableArray();
        Assert.Equal(solver.Solve(study.Model, new AnalysisRequest(Stiffness: Tangent.StoryMass, Gravity: 0, Loads: direct)).U.AsEnumerable(), study.Result.U);
    }

    [Fact]
    public async Task TablesListEveryItemAndKeepTheSigns()
    {
        var session = Model();
        var api = new StructuralModel(session);
        Assert.Throws<InvalidOperationException>(() => api.Results.Tables());
        await api.Analyze.RunAll(new BuildingAnalysis());
        var tables = api.Results.Tables();
        var push = tables.Run.Cases.Single(c => c.Name == Push).Result;
        var nodes = tables.Run.Model.Nodes;

        Assert.Equal([ResultTableKind.Modes], tables.Available(new("Shapes")).AsEnumerable());
        Assert.Equal(4, tables.Create(ResultTableKind.Modes, new("Shapes")).Rows.Length);

        var moved = tables.Create(ResultTableKind.JointDisplacements, new(Push));
        Assert.Equal(nodes.Length, moved.Rows.Length);
        Assert.Equal(push.U[6 * 5], (double)moved.Rows[5][2]);
        var frames = tables.Create(ResultTableKind.FrameForces, new("Sway", true));
        Assert.Equal(2 * push.Store.Frames.Length, frames.Rows.Length);
        int step = frames.Columns.Select(c => c.Name).ToList().IndexOf("Step");
        Assert.All(frames.Rows.Chunk(2), pair =>
        {
            Assert.Equal(["Max", "Min"], pair.Select(r => (string)r[step]));
            Assert.All(Enumerable.Range(step + 1, 6), i => Assert.True((double)pair[0][i] >= (double)pair[1][i]));
        });
        var supports = tables.Create(ResultTableKind.JointReactions, new(Push));
        Assert.Equal(nodes.Count(n => n.Restraints != 0), supports.Rows.Length);
        Assert.Equal(-20000, supports.Rows.Sum(r => (double)r[2]), 1e-5);

        // Drift by hand for every joint of every story, against the largest one listed.
        var drifts = tables.Create(ResultTableKind.StoryDrifts, new(Push));
        Assert.Equal(6, drifts.Rows.Length);
        foreach (var row in drifts.Rows.Where(r => (string)r[1] == "X"))
        {
            double largest = 0;
            for (int i = 0; i < nodes.Length; i++)
            for (int j = 0; j < nodes.Length; j++)
            {
                var d = nodes[i].Position - nodes[j].Position;
                if (nodes[i].Story != (string)row[0] || d.X != 0 || d.Y != 0 || !(d.Z > 0 && d.Z < 5)) continue;
                largest = Math.Max(largest, Math.Abs(push.U[6 * i] - push.U[6 * j]) / d.Z);
            }
            Assert.True(largest > 0);
            Assert.Equal(largest, (double)row[2], 1e-15);
        }
    }

    [Fact]
    public void CsvKeepsTextAsText()
    {
        ResultTable table = new(ResultTableKind.JointReactions, [new("Joint", ResultQuantity.Text), new("FX", ResultQuantity.Force)],
            [["=1+1", 1500.0], ["a,\"b\"", -0.1]]);
        string text = CsvTable.Write(table, c => c.Quantity == ResultQuantity.Text ? c.Name : c.Name + " (kN)", (v, _) => v / 1000);
        Assert.Equal("Joint,FX (kN)\r\n'=1+1,1.5\r\n\"a,\"\"b\"\"\",-0.0001\r\n", text);
    }
}
