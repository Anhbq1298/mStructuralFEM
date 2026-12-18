using Structural.Application.Interop;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

public sealed class DiagnosticChecks
{
    private static readonly Elastic Concrete = new(30e9, 0.2, 24000);

    private static Building Beam() => new(
        [new("A", "L1", default, 63), new("B", "L1", new(2, 0, 0))],
        [new("B1", 0, 1, Concrete, 0.2, 0.3)], []);

    private static readonly PhysicalObject Line = new("B1", "L1", "BEAM", "", [0, 1], [0], 12);

    [Fact]
    public void MultipleFailuresCarryLocationsAndBlockSave()
    {
        var original = Beam();
        var invalid = original with
        {
            Nodes = original.Nodes.SetItem(0, original.Nodes[0] with { Restraints = 64 }),
            Frames = [original.Frames[0] with { Width = 0, Factors = new(Axial: -1) }],
            Panels = [new("W1", 0, 1, 9, Concrete, -1)]
        };
        var report = NativeBuilding.Validate(invalid);
        Assert.False(report.IsValid);
        Assert.Contains(report.Diagnostics, d => d.Code == "MS1001" && d.ObjectRef == new ObjectRef("Point", "A", "L1"));
        Assert.Equal(2, report.Diagnostics.Count(d => d.Code == "MS1002" && d.ObjectRef.Label == "B1"));
        Assert.Contains(report.Diagnostics, d => d.Code == "MS1003" && d.ObjectRef.Label == "W1");
        var file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        var failure = Assert.Throws<InvalidDataException>(() => NativeBuilding.Save(file, invalid));
        Assert.Contains("MS1001", failure.Message);
        Assert.Contains("MS1002", failure.Message);
        Assert.Contains("MS1003", failure.Message);
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData("BEAM", "", "MS1100", Severity.Info, "Verified")]
    [InlineData("", "", "MS1101", Severity.Info, "Inferred")]
    [InlineData("BEAM", "Other", "MS1102", Severity.Warning, "Section conflict")]
    [InlineData("COLUMN", "", "MS1103", Severity.Warning, "Check geometry")]
    public void CatalogRetainsLegacyStatuses(string type, string section, string code, Severity severity, string legacy)
    {
        var model = Beam() with { Members = [Line with { Type = type, Section = section }] };
        var result = NativeBuilding.Validate(model);
        Assert.True(result.IsValid);
        var diagnostic = Assert.Single(result.Diagnostics);
        var member = Assert.Single(MemberCatalog.Classify(model));
        Assert.Equal(new MemberId(MemberFamily.Frame, "B1", "L1"), member.Id);
        Assert.Equal(member.Id.Location, diagnostic.ObjectRef);
        Assert.Equal(legacy, member.Validation);
        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(severity, diagnostic.Severity);
    }

    [Fact]
    public void BrokenLinksDoNotHideOtherMemberWarnings()
    {
        var model = Beam() with
        {
            Members = [Line with { Type = "COLUMN" }, Line with { Label = "Duplicate" },
                Line with { Label = "OutOfRange", ElementIndices = [99] }]
        };
        var report = MemberCatalog.Inspect(model);
        Assert.Equal(MemberRole.Review, Assert.Single(report.Members).Role);
        Assert.False(report.Validation.IsValid);
        Assert.Contains(report.Validation.Diagnostics, d => d.Code == "MS1103");
        var errors = report.Validation.Diagnostics.Where(d => d.Severity == Severity.Error);
        Assert.Equal(["Duplicate", "OutOfRange"], errors.Select(d => d.ObjectRef.Label));
        Assert.All(errors, d => Assert.Equal("MS1005", d.Code));
        Assert.Throws<InvalidDataException>(() => MemberCatalog.Classify(model));
    }

    [Fact]
    public void PreparedSnapshotCollectsIndependentInputAndConstraintErrors()
    {
        var prepared = new AnalysisInput("synthetic", [new("L1", 2), new("L2", 1)], [0, -100], [-1, 1],
            [0, -1, -1, -1, -1, -1, 1, 2, -1, 3, 4, 5], [], 0, "test", [Line], []);
        var model = Beam() with { Members = [Line], Input = prepared };
        var result = NativeBuilding.Validate(model);
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1004");
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1006" && d.ObjectRef.Label == "L2");
        Assert.Contains(result.Diagnostics, d => d.Code == "MS1007" && d.ObjectRef.Label == "A");
        Assert.Equal(["A", "B"], result.Diagnostics.Where(d => d.Code == "MS1008").Select(d => d.ObjectRef.Label));
    }

    [Fact]
    public void TypedLocationsAndReportsAreImmutableSnapshots()
    {
        var id = ObjectId.New();
        var location = new ObjectRef("Frame", "B1", "L1", id);
        var bag = new DiagnosticBag();
        Assert.Throws<ArgumentException>(() => bag.Error("MS100X", location, "Invalid code."));
        bag.Error("MS1002", location, "Bad width.");
        var snapshot = bag.Result();
        bag.Error("MS1002", location, "Bad depth.");
        Assert.Equal(id, Assert.Single(snapshot.Diagnostics).ObjectRef.Id);
        Assert.Equal(2, bag.Result().Diagnostics.Length);
        Assert.NotEqual(DocVersion.New(), DocVersion.New());
    }

    [Fact]
    public void VerificationSupportsCancellation()
    {
        var cancelled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() => NativeBuilding.Validate(Beam(), cancelled));
        Assert.Throws<OperationCanceledException>(() => MemberCatalog.Inspect(Beam(), cancelled));
        Assert.Throws<OperationCanceledException>(() => NativeBuilding.Read("unused", cancelled));
        Assert.Throws<OperationCanceledException>(() => NativeBuilding.Save("unused", Beam(), cancelled));
    }

    [Fact]
    public void VersionOneBytesMatchIndependentEnvelope()
    {
        // Fixed field order and SHA-256 of the compact UTF-8 model, without derived diagnostics.
        const string body = """{"Nodes":[{"Point":"A","Story":"L1","Position":{"X":0,"Y":0,"Z":0},"Restraints":63},{"Point":"B","Story":"L1","Position":{"X":2,"Y":0,"Z":0},"Restraints":0}],"Frames":[{"Id":"B1","I":0,"J":1,"Material":{"E":30000000000,"Nu":0.2,"WeightDensity":24000},"Width":0.2,"Depth":0.3,"Factors":null,"Section":""}],"Panels":[],"Input":null}""";
        const string checksum = "CFC93DB3832E5767C6121A52BCA58A400B85E668CE65B5FF14F30B91874393AF";
        string envelope = $$"""{"Version":1,"Units":"m-N-kg","Model":{{body}},"Checksum":"{{checksum}}"}""";
        var file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.mstructural");
        try
        {
            NativeBuilding.Save(file, Beam());
            Assert.Equal(System.Text.Encoding.UTF8.GetBytes(envelope), File.ReadAllBytes(file));
            Assert.Equal(Beam().Frames[0], Assert.Single(NativeBuilding.Read(file).Frames));
            File.WriteAllText(file, "{");
            var failure = Assert.Throws<InvalidDataException>(() => NativeBuilding.Read(file));
            Assert.Contains("MS1000", failure.Message);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
