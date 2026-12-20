using Structural.Analysis.Meshing;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Application.StructuralAPI;
using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Xunit;

namespace Verification;

public sealed class EtabsPropertyChecks
{
    private const string Text = """
        PROGRAM "ETABS" VERSION "22.7.0"
        UNITS N MM C
        POINT A 0 0
        POINT B 2000 0
        POINTASSIGN A Base RESTRAINT "UX UY UZ RX RY RZ"
        LINE X BEAM A B 0
        LINEASSIGN X Base SECTION R CARDINALPT 8 MAXSTASPC 500 PROPMODM 0 RELEASE "M2I M3I" AUTOMESH YES
        LINELOAD X Base TYPE UNIFF DIR GRAV LC "Super Dead" FVAL 3
        FRAMESECTION R MATERIAL C SHAPE "Concrete Rectangular" D 400 B 200
        FRAMESECTION R JMOD 0.01 I2MOD 0.5
        MATERIAL C TYPE Concrete WEIGHTPERVOLUME 0.000024
        MATERIAL C SYMTYPE Isotropic E 30000 U 0.2
        COMBO "Test set" TYPE "Linear Add"
        COMBO "Test set" LOADCASE "Super Dead" SF -1.2
        COMBO "Test set" LOADCOMBO "Nested" SF 1
        PROJECTINFO COMPANY "Excluded"
        STARTCOMMENTS
        LINEASSIGN invalid
        ENDCOMMENTS
        """;

    private static PhysicalModel Model()
    {
        var initial = PhysicalMigration.FromVersionOne(new(
            [new("A", "Base", default, 63), new("B", "Base", new(2, 0, 0))],
            [new("X", 0, 1, new(30e9, .2, 24000), .2, .4, Section: "R")], []));
        var mesh = Meshing.Build(initial with { Definitions = initial.Definitions with
            { LoadPatterns = [initial.Definitions.LoadPatterns[0] with { SelfWeightMultiplier = .5 }] } });
        var model = PhysicalMigration.FromVersionOne(mesh);
        var input = model.Imported!.Input! with
        {
            SourceHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Text))),
            SourceRecords = NativeBuilding.ReadSourceRecords(Text.Split('\n'))
        };
        model = model with { Imported = model.Imported with { Input = input } };
        return model with { Imported = model.Imported with { Binding = SnapshotEncoding.Binding(model) } };
    }

    [Fact]
    public void PointQueriesUsePhysicalConnectivityAndKeepUnknownValuesAbsent()
    {
        var model = Model();
        var api = new StructuralModel(new Session(model)).PointObj;
        var frame = model.Frames.Single();
        var points = EtabsCatalog.Build(model).Objects.Where(o => o.Point != null).ToDictionary(o => o.Id);
        var origin = Etabs22.Values(points[frame.I]);
        Assert.False(origin.ContainsKey("GetCoordCylindrical.Theta"));
        Assert.False(origin.ContainsKey("GetCoordSpherical.B"));
        Assert.Equal(api.GetRestraint(frame.I).ToArray(), (ImmutableArray<bool>)origin["GetRestraint.Value"]);
        var end = Etabs22.Values(points[frame.J]);
        Assert.False(end.ContainsKey("GetRestraint.Value"));
        Assert.False(end.ContainsKey("GetConnectivity.ObjectName"));
        Assert.Equal(1, end["GetConnectivity.NumberItems"]);
        Assert.Equal(2, Assert.Single((ImmutableArray<int>)end["GetConnectivity.ObjectType"]));
        Assert.Equal(new PointConnection(frame.Id, MemberFamily.Frame, 1), Assert.Single(api.GetConnectivity(frame.J)));
        Assert.Equal(2d, api.GetCoordCylindrical(frame.J).R);
        Assert.Equal(90d, api.GetCoordSpherical(frame.J).B);
        Assert.Throws<OperationCanceledException>(() => api.GetConnectivity(frame.J, new CancellationToken(true)));
    }

    [Fact]
    public void PolarAnglesAndRestraintOrderFollowThePointContract()
    {
        var polar = PointCoordinates.From(new(-3, 3, -Math.Sqrt(18)));
        Assert.InRange(Math.Abs(polar.RadiusXYZ - 6), 0, 1e-12);
        Assert.InRange(Math.Abs(polar.AzimuthDegrees!.Value - 135), 0, 1e-12);
        Assert.InRange(Math.Abs(polar.PolarDegrees!.Value - 135), 0, 1e-12);
        var axis = PointCoordinates.From(new(0, 0, -1));
        Assert.Null(axis.AzimuthDegrees);
        Assert.Equal(180d, axis.PolarDegrees);
        Assert.Equal(new[] { true, false, true, false, true, false },
            (Restraint.U1 | Restraint.U3 | Restraint.R2).Components());
    }

    [Fact]
    public void FieldsStayDistinctFromSolverAssignments()
    {
        var model = Model();
        var catalog = EtabsCatalog.Build(model);
        Assert.Equal("22.7.0", catalog.ProgramVersion);
        Assert.DoesNotContain(catalog.OtherRecords, r => r.Type is "PROJECTINFO" or "STARTCOMMENTS");
        var item = catalog.Objects.Single(o => o.Frame != null);
        Assert.Equal(model.Frames[0].Id, item.Id);
        Assert.Equal(.5, item.Frame!.MaxStationSpacingM);
        Assert.Equal(0, item.Frame.MassModifier);
        Assert.Null(item.Frame.LocalAxisDegrees);
        Assert.Null(item.Guid);
        Assert.Null(model.Frames[0].Assignments);
        var fields = Etabs22.Values(item);
        Assert.Equal(8, fields["GetInsertionPoint_1.CardinalPoint"]);
        Assert.False(fields.ContainsKey("GetGUID.GUID"));
        Assert.Equal(new[] { false, false, false, false, true, true },
            (ImmutableArray<bool>)fields["GetReleases.II"]);
        Assert.Equal(3000, item.Loads.Single().NewtonsPerMetre);
        var rectangle = catalog.Definitions.Single(d => d.Table == "FRAMESECTION");
        Assert.Equal(.2, rectangle.Section!.WidthM);
        Assert.Equal(.01, rectangle.Section.Modifiers.J);
        Assert.Equal(30e9, catalog.Definitions.Single(d => d.Table == "MATERIAL").Material!.EPa);
        var combo = catalog.Definitions.Single(d => d.Table == "COMBO");
        Assert.Equal("Super Dead", combo.Terms[0].Name);
        Assert.Equal(-1.2, combo.Terms[0].Factor);
        Assert.Equal("LOADCOMBO", combo.Terms[1].Kind);
    }

    [Fact]
    public void SemiRigidFloorsRetainRepeatedLoadsAndSeparateSectionModifiers()
    {
        var model = Model();
        var baseStory = model.Points[0].Story;
        var point = new PointObject(Structural.Core.Diagnostics.ObjectId.New(), "C", baseStory, new(2, 1, 0));
        var slab = new SlabSection(new("SL"), model.Definitions.Materials.First().Id, .2);
        var floor = AreaObject.Floor(Structural.Core.Diagnostics.ObjectId.New(), "F", baseStory,
            [model.Points[0].Id, model.Points[1].Id, point.Id], slab.Id);
        var extra = NativeBuilding.ReadSourceRecords([
            "DIAPHRAGM D TYPE SEMIRIGID",
            "POINT C 2000 1000",
            "AREA F FLOOR 3 A B C 0 0 0",
            "SHELLPROP SL PROPTYPE Slab MODELINGTYPE ShellThin SLABTHICKNESS 200",
            "SHELLPROP SL F11MOD 0.5 M11MOD 0.3",
            "AREAASSIGN F Base SECTION SL DIAPH D ANG 57 PROPMODM 0",
            "AREALOAD F Base TYPE UNIFF DIR GRAV LC SD FVAL 0.005",
            "SHELLUNIFORMLOADSET S LOADPAT SD VALUE 0.002",
            "AREALOAD F Base TYPE UNIFLOADSET S"
        ]);
        var input = model.Imported!.Input!;
        var combined = input with { SourceRecords = input.SourceRecords.AddRange(extra.Select(r => r with { Line = r.Line + 30 })) };
        var catalog = EtabsCatalog.Build(model with
        {
            Imported = model.Imported with { Input = combined },
            Points = model.Points.Add(point),
            Areas = [floor],
            Definitions = model.Definitions with { ShellSections = [slab] }
        });
        var item = catalog.Objects.Single(o => o.Area != null);
        var corner = catalog.Objects.Single(o => o.Id == model.Points[0].Id);
        Assert.Equal(new[] { 2, 5 }, (ImmutableArray<int>)Etabs22.Values(corner)["GetConnectivity.ObjectType"]);
        Assert.Equal("SEMIRIGID", item.Area!.DiaphragmType);
        Assert.Null(floor.Diaphragm);
        Assert.Equal(57, item.Area.LocalAxisDegrees);
        Assert.Equal(0, item.Area.MassModifier);
        Assert.Equal([5000d, 2000d], item.Loads.Select(l => l.NewtonsPerSquareMetre!.Value));
        Assert.Single(catalog.Diagnostics);
        Assert.Equal(1, Etabs22.Values(item)["GetLoadUniform.NumberItems"]);
        Assert.Equal(.3, catalog.Definitions.Single(d => d.Table == "SHELLPROP").Section!.Modifiers.M11);
    }

    [Fact]
    public void RejectBadSourcesAndKeepOriginal()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        string source = Path.Combine(folder, "input.$et");
        string original = Path.Combine(folder, "original.mstructural");
        string target = Path.Combine(folder, "output.mstructural");
        try
        {
            NativeBuilding.SavePhysical(original, Model());
            byte[] before = File.ReadAllBytes(original);
            File.WriteAllText(source, "different");
            Assert.Throws<InvalidDataException>(() => NativeBuilding.AttachSource(source, original, target));
            Assert.False(File.Exists(target));
            File.WriteAllText(source, Text);
            NativeBuilding.AttachSource(source, original, target);
            Assert.Equal(before, File.ReadAllBytes(original));
            Assert.Equal(before, File.ReadAllBytes(target));
            Assert.Throws<InvalidDataException>(() => NativeBuilding.AttachSource(source, original, target));
            Assert.Equal(3, EtabsCatalog.Build(NativeBuilding.ReadPhysical(target)).Objects.Length);
        }
        finally
        {
            File.Delete(target);
            File.Delete(original);
            File.Delete(source);
            Directory.Delete(folder);
        }
    }

    [Fact]
    public void ErrorsIncludeLineNumbersAndRespectCancellation()
    {
        var error = Assert.Throws<InvalidDataException>(() => NativeBuilding.ReadSourceRecords(["UNITS N MM", "POINT \"A"]));
        Assert.Contains("Line 2", error.Message);
        var model = Model();
        var bad = model.Imported!.Input! with
        {
            SourceRecords = NativeBuilding.ReadSourceRecords(Text.Replace("CARDINALPT 8", "CARDINALPT 0").Split('\n'))
        };
        Assert.Contains("Line 7", Assert.Throws<InvalidDataException>(() =>
            EtabsCatalog.Build(model with { Imported = model.Imported with { Input = bad } })).Message);
        Assert.Throws<OperationCanceledException>(() => EtabsCatalog.Build(model, new(true)));
    }
}
