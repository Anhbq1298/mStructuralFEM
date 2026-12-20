using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Meshing;
using Structural.Analysis.Results;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

public sealed class E2kChecks
{
    private static PhysicalModel Demo() =>
        BuildingText.ParsePhysical(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));

    private static PhysicalModel Assigned() => NativeBuilding.ReadPhysical(
        Path.Combine(AppContext.BaseDirectory, "PhysicalV2", "Assigned.mstructural"));

    private static PhysicalModel Again(E2kExport export) => E2kImporter.Import(export.Text.Split('\n')).Model;

    private static BuildingResult Solve(PhysicalModel model, int modes) => new BuildingAnalysis().Solve(Meshing.Build(model), modes);

    private static void SameResponse(PhysicalModel expected, PhysicalModel actual, int modes)
    {
        var (a, b) = (Solve(expected, modes), Solve(actual, modes));
        Assert.Equal(a.WeightN, b.WeightN, a.WeightN * 1e-10);
        Assert.Equal(a.MassKg.Sum(), b.MassKg.Sum(), a.MassKg.Sum() * 1e-10);
        foreach (var (x, y) in a.Modes.Zip(b.Modes)) Assert.Equal(x.Period, y.Period, x.Period * 1e-7);
        Assert.Equal(a.Modes.Length, b.Modes.Length);
    }

    [Fact]
    public void RoundTripKeepsGeometryAssignmentsAndResponse()
    {
        var model = Demo();
        var export = E2kExporter.Export(model);
        Assert.Empty(export.Report.Items);
        var import = E2kImporter.Import(export.Text.Split('\n'));
        Assert.Empty(import.Report.Items);
        Assert.Equal(export.Report.Counts, import.Report.Counts);
        var copy = import.Model;
        static string Describe(PhysicalModel m)
        {
            var p = m.Points.ToDictionary(x => x.Id);
            string At(ObjectId id) => $"{p[id].Label}@{p[id].Story.Value}{p[id].Position}{p[id].Restraints}";
            var rows = m.Frames.Select(f => $"{f.Label} {f.Story} {At(f.I)} {At(f.J)} {f.Section} {f.Role(p)}")
                .Concat(m.Areas.Select(a => $"{a.Label} {a.Story} {a.Role} {a.Section} {string.Join(' ', a.Corners.Select(At))}"));
            return string.Join('\n', rows.Order(StringComparer.Ordinal));
        }
        Assert.Equal(Describe(model), Describe(copy));
        Assert.Equal(model.Definitions.FrameSections.ToArray(), copy.Definitions.FrameSections.ToArray());
        Assert.Equal(model.Definitions.ShellSections.ToArray(), copy.Definitions.ShellSections.ToArray());
        Assert.Equal(model.Definitions.Materials.ToArray(), copy.Definitions.Materials.ToArray());
        SameResponse(model, copy, 6);
        Assert.Equal(export.Text, E2kExporter.Export(copy).Text);
    }

    [Theory]
    [InlineData("KN", "M")]
    [InlineData("N", "MM")]
    [InlineData("KN", "MM")]
    public void UnitsConvertWithinRoundoff(string force, string length)
    {
        var model = Demo();
        var copy = Again(E2kExporter.Export(model, E2kUnits.Find(force, length)));
        foreach (var (a, b) in model.Definitions.Materials.Zip(copy.Definitions.Materials))
        {
            Assert.Equal(a.E, b.E, a.E * 1e-12);
            Assert.Equal(a.WeightDensity, b.WeightDensity, a.WeightDensity * 1e-12);
        }
        var expected = model.Points.Select(p => (p.Label, p.Story)).ToHashSet();
        Assert.True(expected.SetEquals(copy.Points.Select(p => (p.Label, p.Story))));
        foreach (var p in model.Points)
        {
            var q = copy.Points.Single(x => x.Label == p.Label && x.Story == p.Story);
            Assert.Equal(0, (p.Position - q.Position).Length(), 1e-12);
        }
    }

    [Fact]
    public void ModifiersMoveToSectionCopiesWithoutChangingTheResponse()
    {
        var model = Assigned();
        // Offsets and partial fixity have no confirmed keyword, so this case leaves them out.
        model = model with
        {
            Frames = [.. model.Frames.Select(f => f with { Assignments = null })],
            Definitions = model.Definitions with { FrameSections = [.. model.Definitions.FrameSections.Select(s =>
                s.Id.Value == "C400x400" ? (FrameSection)new GeneralSection(s.Id, s.Material, 0.16, 0.13, 0.12, 0.003, 0.002, 0.0022) : s)] }
        };
        var export = E2kExporter.Export(model);
        Assert.Contains(export.Report.Items, i => i.Outcome == ExchangeOutcome.Mapped && i.Item == "C1 @ L01" && i.Note.Contains("C400x400 m1"));
        Assert.Contains(export.Report.Items, i => i.Kind == "Frame section" && i.Note.StartsWith("General section"));
        Assert.Contains(export.Report.Items, i => i.Kind == "Group" && i.Item == "Core");
        var copy = Again(export);
        Assert.Equal(DiaphragmRigidity.Rigid, Assert.Single(copy.Definitions.Diaphragms).Rigidity);
        Assert.Equal("P1", copy.Areas.Single(a => a.Label == "W1").Pier);
        SameResponse(model, copy, 3);
        // The first pass assigns plan labels. Later passes repeat the same file.
        var second = E2kExporter.Export(copy).Text;
        Assert.Equal(second, E2kExporter.Export(Again(new(second, export.Report))).Text);
    }

    [Fact]
    public void EveryOmittedAssignmentIsReported()
    {
        var model = Assigned();
        var top = model.Points.Last();
        model = model with { Points = model.Points.Replace(top, top with { Springs = new(KZ: 1), Mass = new(MX: 1) }) };
        var items = E2kExporter.Export(model).Report.Items.Where(i => i.Outcome == ExchangeOutcome.NotTransferred).ToArray();
        foreach (var text in new[] { "Partial fixity M3 at end I", "End length offsets", "Joint springs", "Added joint mass" })
        {
            Assert.Single(items, i => i.Note.StartsWith(text));
        }
    }

    [Fact]
    public void UnsupportedGeometryIsRejectedNotDropped()
    {
        var model = Demo();
        var column = model.Frames.First();
        var reversed = model with { Frames = model.Frames.Replace(column, column with { I = column.J, J = column.I }) };
        Assert.Contains("runs downward", Assert.Throws<InvalidDataException>(() => E2kExporter.Export(reversed)).Message);
        var point = model.Points.Last();
        var raised = model with { Points = model.Points.Replace(point, point with { Position = point.Position with { Z = point.Position.Z + 0.1 } }),
            Areas = [] };
        Assert.Contains("off its story level", Assert.Throws<InvalidDataException>(() => E2kExporter.Export(raised)).Message);
    }

    [Fact]
    public void ImportReportsWhatItDoesNotRead()
    {
        var text = E2kExporter.Export(Demo()).Text.Replace("  END", "  COMBO \"U\" TYPE \"Envelope\"\r\n  FUNCTION \"F\" FUNCTYPE \"SPECTRUM\"\r\n  END");
        var report = E2kImporter.Import(text.Split('\n')).Report;
        Assert.Equal(["COMBO", "FUNCTION"], report.Items.Select(i => i.Kind).Order(StringComparer.Ordinal));
        Assert.All(report.Items, i => Assert.Equal(ExchangeOutcome.NotTransferred, i.Outcome));
    }

    [Fact]
    public void Version3FieldsNeedVersion3Files()
    {
        var model = Demo();
        Assert.Equal(2, PhysicalSchema.VersionFor(model));
        var extended = model with { Definitions = model.Definitions with { Groups = [] } };
        Assert.Equal(3, PhysicalSchema.VersionFor(extended));
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.SavePhysical(path, extended);
            Assert.NotEmpty(NativeBuilding.Read(path).Frames);
            var text = File.ReadAllText(path);
            Assert.StartsWith("{\"Version\":3,", text);
            File.WriteAllText(path, text.Replace("{\"Version\":3,", "{\"Version\":2,"));
            Assert.Contains("version 3 fields", Assert.Throws<InvalidDataException>(() => NativeBuilding.ReadPhysical(path)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
