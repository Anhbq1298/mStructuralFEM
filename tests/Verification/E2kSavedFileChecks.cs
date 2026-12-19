using Structural.Application.Interop.E2k;
using Structural.Core.Domain;
using Xunit;

namespace Verification;

/// <summary>A synthetic model spelled the way ETABS 22.7 saves one. All names and values are invented.</summary>
public sealed class E2kSavedFileChecks
{
    private const string Saved = """
        $ PROGRAM INFORMATION
          PROGRAM  "ETABS"  VERSION "22.7.0"
          UNITS  "N"  "MM"  "C"
          STORY "T1"  HEIGHT 3000
          STORY "G0"  ELEV 500
          GRIDSYSTEM "Turned"  TYPE "CARTESIAN"  UX 1000 UY 2000 RZ 30 BUBBLESIZE 1250
          GRID "Turned"  LABEL "1"  DIR "X"  COORD 0 VISIBLE "Yes"  BUBBLELOC "End"
          GRID "Turned"  LABEL "2"  DIR "X"  COORD 4000 VISIBLE "No"  BUBBLELOC "Start"
          GRID "Turned"  LABEL "A"  DIR "Y"  COORD 0 VISIBLE "Yes"  BUBBLELOC "Start"
          DIAPHRAGM "F1"    TYPE SEMIRIGID
          MATERIAL  "Bar"    TYPE "Rebar"    WEIGHTPERVOLUME 7.7E-05
          MATERIAL  "Bar"    SYMTYPE "Uniaxial"  E 200000  A 1.17E-05
          MATERIAL  "Bar"  FY 500  FU 550 FYE 550  FUE 600
          MATERIAL  "Mix"    TYPE "Concrete"    WEIGHTPERVOLUME 2.5E-05
          MATERIAL  "Mix"    SYMTYPE "Isotropic"  E 30000  U 0.2  A 1E-05
          MATERIAL  "Mix"    FC 30
          MATERIAL  "Mix"  STRAIN -0.002 STRESS -30 POINTID "A"
          MATERIAL  "Mix"  STRAIN 0 STRESS 0 POINTID "B"
          FRAMESECTION  "Post"  MATERIAL "Mix"  SHAPE "Concrete Rectangular"  D 500 B 400
          SHELLPROP  "Plank"  PROPTYPE  "Slab"  MATERIAL "Mix"  MODELINGTYPE "Membrane"  ONEWAYLOADDIST "Yes"  SLABTYPE "Slab"  SLABTHICKNESS 200
          SHELLPROP  "Core"  PROPTYPE  "Wall"  MATERIAL "Mix"  MODELINGTYPE "ShellThin"  WALLTHICKNESS 300
          POINT "1"  0 0
          POINT "2"  6000 0
          POINT "3"  7000 4000
          POINT "4"  0 4000
          LINE  "C1"  COLUMN  "3"  "3"  1
          LINE  "B1"  BEAM  "1"  "2"  0
          AREA "W1"  PANEL  4  "4"  "1"  "1"  "4"  1  1  0  0
          AREA "F1"  FLOOR  4  "1"  "2"  "3"  "4"  0  0  0  0
          POINTASSIGN  "1"  "G0"  RESTRAINT "UX UY UZ"
          LINEASSIGN  "C1"  "T1"  SECTION "Post"  MINNUMSTA 3 AUTOMESH "YES"
          LINEASSIGN  "B1"  "T1"  SECTION "Post"  RELEASE "M2I M3I"CARDINALPT 8  MAXSTASPC 500 AUTOMESH "YES"
          AREAASSIGN  "W1"  "T1"  SECTION "Core"  PIER  "P1"  CARDINALPOINT "MIDDLE"
          AREAASSIGN  "F1"  "T1"  SECTION "Plank"  DIAPH  "F1"  CARDINALPOINT "TOP"
          LOADPATTERN "Self"  TYPE  "Dead"  SELFWEIGHT  1
          LOADPATTERN "Use"  TYPE  "Live"  SELFWEIGHT  0
          LOADPATTERN "Hot"  TYPE  "Temperature"  SELFWEIGHT  0
          PDELTA  METHOD "ITERATIVE"  TOL 0.0001
          PDELTA  LOAD "Self"  FACTOR 1.35
          MASSSOURCE  "M"    INCLUDEELEMENTS "Yes"    INCLUDELOADS "Yes"    INCLUDELATERALMASS "Yes"    INCLUDEVERTICALMASS "No"
          MASSSOURCELOAD  "M"  "Use"  0.3
          LOADCASE "Plain"  TYPE  "Linear Static"  INITCOND  "NONE"
          LOADCASE "Plain"  LOADPAT  "Self"  SF  1
          LOADCASE "Second"  TYPE  "Linear Static"  INITCOND  "PRESET"
          LOADCASE "Second"  LOADPAT  "Use"  SF  1
          COMBO "U1"  TYPE "Linear Add"
          COMBO "U1"  DESIGN "Concrete"  COMBOTYPE "Strength"
          COMBO "U1"  LOADCASE "Plain"  SF 1.35
          COMBO "U1"  LOADCASE "Second"  SF 1.5
          COMBO "Env"  TYPE "Envelope"
          COMBO "Env"  LOADCOMBO "U1"  SF 1
          END
        """;

    [Fact]
    public void SavedSpellingsAreRead()
    {
        var import = E2kImporter.Import(Saved.Split('\n'));
        var model = import.Model;
        var d = model.Definitions;
        Assert.Equal([0.5, 3.5], d.Stories.Select(s => s.Elevation));

        // Grid 2 crosses grid A 4 m along a line turned 30 degrees counter-clockwise from X.
        var grid = Assert.Single(d.Grids);
        var at = grid.ToGlobal(grid.Lines[1].Ordinate, grid.Lines[2].Ordinate);
        Assert.Equal(1 + 2 * Math.Sqrt(3), at.X, 1e-12);
        Assert.Equal(4, at.Y, 1e-12);
        Assert.False(grid.Lines[1].Visible);
        Assert.False(grid.Lines[1].BubbleAtEnd);

        var bar = d.Materials.Single(m => m.Id.Value == "Bar");
        Assert.Equal((MaterialKind.Rebar, 0d), (bar.Kind, bar.Nu));
        Assert.Equal(2e11, bar.E, 1);
        Assert.Equal(GravityDistribution.OneWay, d.ShellSections.Single(s => s.Id.Value == "Plank").Distribution);
        Assert.Equal(AreaRole.Wall, model.Areas.Single(a => a.Label == "W1").Role);
        var beam = model.Frames.Single(f => f.Label == "B1").Assignments!;
        Assert.Equal(8, beam.CardinalPoint);
        Assert.Equal((0d, 0d), (beam.Releases.I.M2, beam.Releases.I.M3));
        Assert.Equal(LoadPatternType.Other, d.LoadPatterns.Single(p => p.Id.Value == "Hot").Type);
        Assert.Equal([StiffnessSource.Unstressed, StiffnessSource.PresetPDelta], d.Cases.Select(c => c.Stiffness.Source));
        Assert.Equal([CombinationKind.LinearAdd, CombinationKind.Envelope], d.Combinations.Select(c => c.Kind));
        Assert.Equal(PDeltaMethod.IterativeLoads, d.PDelta!.Method);
        Assert.Equal(1.35, Assert.Single(d.PDelta.Loads).Factor);

        Assert.Contains(import.Report.Items, i => i.Item == "Mix" && i.Note.Contains("2 points"));
        Assert.Contains(import.Report.Items, i => i.Item == "2 objects" && i.Note.Contains("AUTOMESH"));
        Assert.Contains(import.Report.Items, i => i.Item == "Bar" && i.Outcome == ExchangeOutcome.Mapped);
        Assert.Equal(3, PhysicalSchema.VersionFor(model));
    }

    [Fact]
    public void WrittenFilesUseTheSavedSpellings()
    {
        var model = E2kImporter.Import(Saved.Split('\n')).Model;
        var export = E2kExporter.Export(model, E2kUnits.Find("N", "MM"));
        Assert.Empty(export.Report.Items);
        Assert.Contains("PANEL", export.Text);
        Assert.DoesNotContain("\"WALL\"", export.Text);
        var copy = E2kImporter.Import(export.Text.Split('\n'));
        Assert.Equal(export.Report.Counts, copy.Report.Counts);
        Assert.Equal(model.Definitions.Grids[0].Lines.ToArray(), copy.Model.Definitions.Grids[0].Lines.ToArray());
        Assert.Equal(model.Definitions.Cases.Select(c => c.Stiffness), copy.Model.Definitions.Cases.Select(c => c.Stiffness));
        Assert.Equal(model.Definitions.Combinations.Select(c => c.Kind), copy.Model.Definitions.Combinations.Select(c => c.Kind));
        Assert.Equal(model.Definitions.PDelta!.Loads.ToArray(), copy.Model.Definitions.PDelta!.Loads.ToArray());
    }

    [Fact]
    public void OneWayMembraneFloorsAreStoredButNotAnalysed()
    {
        var model = E2kImporter.Import(Saved.Split('\n')).Model;
        Assert.True(model.Validate().IsValid);
        Assert.Contains(AnalysisSupport.Check(model).Diagnostics, x => x.Message.Contains("gravity distribution"));
    }

    [Fact]
    public void OlderWallSpellingIsStillRead() =>
        Assert.Equal(AreaRole.Wall, E2kImporter.Import(Saved.Replace("PANEL", "WALL").Split('\n')).Model.Areas.Single(a => a.Label == "W1").Role);
}
