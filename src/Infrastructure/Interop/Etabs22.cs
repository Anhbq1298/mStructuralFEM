using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Globalization;

namespace Structural.Application.Interop;

// A sparse read-only projection. A missing output has no established value.
// Length, force and stress use m, N and Pa. API assignment angles use degrees.
public static class Etabs22
{
    public static string Interface(SourceObject item) =>
        item.Frame != null ? "cFrameObj" : item.Area != null ? "cAreaObj" : "cPointObj";

    public static ImmutableSortedDictionary<string, object> Values(SourceObject item)
    {
        var fields = ImmutableSortedDictionary.CreateBuilder<string, object>(StringComparer.Ordinal);
        void Set(string key, object? value)
        {
            if (value != null) fields.Add(key, value);
        }
        Set("GetLabelFromName.Label", item.Label);
        Set("GetLabelFromName.Story", item.Story);
        Set("GetNameFromLabel.Name", item.UniqueName);
        Set("GetGUID.GUID", item.Guid);
        if (item.Point is { } point)
        {
            Set("GetCoordCartesian.X", point.PositionM.X);
            Set("GetCoordCartesian.Y", point.PositionM.Y);
            Set("GetCoordCartesian.Z", point.PositionM.Z);
            var polar = PointCoordinates.From(point.PositionM);
            Set("GetCoordCylindrical.R", polar.RadiusXY);
            Set("GetCoordCylindrical.Theta", polar.AzimuthDegrees);
            Set("GetCoordCylindrical.Z", point.PositionM.Z);
            Set("GetCoordSpherical.R", polar.RadiusXYZ);
            Set("GetCoordSpherical.A", polar.AzimuthDegrees);
            Set("GetCoordSpherical.B", polar.PolarDegrees);
            if (point.Connections is { } connections)
            {
                Set("GetConnectivity.NumberItems", connections.Length);
                Set("GetConnectivity.ObjectType", connections.Select(c => c.Family switch
                {
                    MemberFamily.Frame => 2,
                    MemberFamily.Shell => 5,
                    _ => throw new InvalidDataException("MS1701 Unknown connected object family.")
                }).ToImmutableArray());
            }
            Set("GetDiaphragm.DiaphragmName", point.Diaphragm);
            if (point.Restraints is { } mask)
                Set("GetRestraint.Value", mask.Components());
        }
        if (item.Frame is { } frame)
        {
            Set("GetSection.PropName", frame.Section.Value);
            Set("GetDesignOrientation.DesignOrientation", frame.Role.ToString());
            Set("GetLocalAxes.Ang", frame.LocalAxisDegrees);
            Set("GetInsertionPoint.CardinalPoint", frame.CardinalPoint);
            Set("GetInsertionPoint_1.CardinalPoint", frame.CardinalPoint);
            Set("GetPier.PierName", frame.Pier);
            Set("GetSpandrel.SpandrelName", frame.Spandrel);
            if (frame.MaxStationSpacingM != null || frame.MinimumStations != null)
            {
                Set("GetOutputStations.MyType", frame.MaxStationSpacingM != null ? 1 : 2);
                Set("GetOutputStations.MaxSegSize", frame.MaxStationSpacingM);
                Set("GetOutputStations.MinSections", frame.MinimumStations);
            }
            if (frame.Releases is { } releases)
            {
                Set("GetReleases.II", releases.I.Components().Select(x => x.HasValue).ToImmutableArray());
                Set("GetReleases.JJ", releases.J.Components().Select(x => x.HasValue).ToImmutableArray());
            }
        }
        if (item.Area is { } area)
        {
            Set("GetProperty.PropName", area.Section.Value);
            Set("GetDesignOrientation.DesignOrientation", area.IsWall ? "Wall" : "Floor");
            Set("GetPoints.NumberPoints", area.Corners.Length);
            Set("GetDiaphragm.DiaphragmName", area.Diaphragm);
            Set("GetLocalAxes.Ang", area.LocalAxisDegrees);
            Set("GetPier.PierName", area.Pier);
            Set("GetSpandrel.SpandrelName", area.Spandrel);
        }
        if (!item.Loads.IsEmpty && item.Frame != null && item.Loads.All(l => l.NewtonsPerMetre.HasValue))
        {
            var values = item.Loads.Select(l => l.NewtonsPerMetre!.Value).ToImmutableArray();
            Set("GetLoadDistributed.NumberItems", values.Length);
            Set("GetLoadDistributed.LoadPat", item.Loads.Select(l => l.Pattern).ToImmutableArray());
            Set("GetLoadDistributed.Val1", values);
            Set("GetLoadDistributed.Val2", values);
            Set("GetLoadDistributed.MyType", Enumerable.Repeat(1, values.Length).ToImmutableArray());
            if (item.Loads.All(l => l.Direction == "GRAV"))
            {
                Set("GetLoadDistributed.CSys", Enumerable.Repeat("Global", values.Length).ToImmutableArray());
                Set("GetLoadDistributed.Dir", Enumerable.Repeat(10, values.Length).ToImmutableArray());
            }
        }
        if (item.Area != null)
        {
            var direct = item.Loads.Where(l => l.Set == null && l.NewtonsPerSquareMetre.HasValue).ToArray();
            if (direct.Length != 0)
            {
                Set("GetLoadUniform.NumberItems", direct.Length);
                if (direct.All(l => l.Direction == "GRAV"))
                {
                    Set("GetLoadUniform.CSys", Enumerable.Repeat("Global", direct.Length).ToImmutableArray());
                    Set("GetLoadUniform.Dir", Enumerable.Repeat(10, direct.Length).ToImmutableArray());
                }
                Set("GetLoadUniform.LoadPat", direct.Select(l => l.Pattern).ToImmutableArray());
                Set("GetLoadUniform.Value", direct.Select(l => l.NewtonsPerSquareMetre!.Value).ToImmutableArray());
            }
        }
        return fields.ToImmutable();
    }

    public static string? Interface(SourceDefinition item) => item.Table switch
    {
        "MATERIAL" => "cPropMaterial",
        "FRAMESECTION" => "cPropFrame",
        "SHELLPROP" => "cPropArea",
        "STORY" => "cStory",
        "DIAPHRAGM" => "cDiaphragm",
        "LOADPATTERN" => "cLoadPatterns",
        "LOADCASE" => "cLoadCases",
        "COMBO" => "cCombo",
        _ => null
    };

    public static ImmutableSortedDictionary<string, object> Values(SourceDefinition item)
    {
        var fields = ImmutableSortedDictionary.CreateBuilder<string, object>(StringComparer.Ordinal);
        void Set(string key, object? value)
        {
            if (value != null) fields.Add(key, value);
        }
        string? Attribute(string name) => item.Attributes.FirstOrDefault(a => a.Key == name)?.Value;
        if (item.Material is { } material)
        {
            Set("GetWeightAndMass.W", material.WeightNPerM3);
            if (material.Kind is "Concrete" or "Rebar" or "Steel" or "Tendon")
                Set("GetTypeOAPI.MatType", material.Kind);
            if (Attribute("SYMTYPE") == "Isotropic")
            {
                Set("GetMPIsotropic.E", material.EPa);
                Set("GetMPIsotropic.U", material.Poisson);
                Set("GetMPIsotropic.A", material.ThermalExpansion);
            }
            if (material.Kind == "Concrete") Set("GetOConcrete_1.Fc", material.FcPa);
        }
        if (item.Section is { Shape: "Concrete Rectangular" } frame)
        {
            Set("GetTypeOAPI.PropType", "Rectangular");
            Set("GetRectangle.MatProp", frame.Material);
            Set("GetRectangle.T2", frame.WidthM);
            Set("GetRectangle.T3", frame.DepthM);
        }
        if (item.Section is { Shape: "Slab" or "Wall" } shell)
        {
            Set($"Get{shell.Shape}.MatProp", shell.Material);
            Set($"Get{shell.Shape}.Thickness", shell.ThicknessM);
            Set($"Get{shell.Shape}.ShellType", shell.Modeling);
            if (shell.Shape == "Slab") Set("GetSlab.SlabType", Attribute("SLABTYPE"));
        }
        if (item.Table == "FRAMESECTION") Set("GetMaterial.MatProp", item.Section?.Material);
        if (item.Table == "SHELLPROP") Set("GetTypeOAPI.PropType", 1);
        if (item.Table == "STORY")
        {
            if (Attribute("HEIGHT") is string height)
                Set("GetHeight.Height", double.Parse(height, CultureInfo.InvariantCulture) / 1000);
            if (Attribute("ELEV") is string elevation)
                Set("GetElevation.Elevation", double.Parse(elevation, CultureInfo.InvariantCulture) / 1000);
        }
        if (item.Table == "LOADCASE")
        {
            string? type = Attribute("TYPE") switch
            {
                "Linear Static" => "LinearStatic",
                "Modal - Eigen" or "Modal - Ritz" => "Modal",
                "Response Spectrum" => "ResponseSpectrum",
                _ => null
            };
            Set("GetTypeOAPI.CaseType", type);
            Set("GetTypeOAPI_1.CaseType", type);
        }
        if (item.Table == "LOADPATTERN")
        {
            Set("GetLoadType.MyType", Attribute("TYPE") switch
            {
                "Super Dead" => "SuperDead",
                "Seismic" => "Quake",
                "Dead" or "Live" or "Notional" or "Wind" or "Other" or "Temperature" or "Construction" => Attribute("TYPE"),
                _ => null
            });
        }
        if (item.Table == "DIAPHRAGM" && Attribute("TYPE") is "SEMIRIGID" or "RIGID")
            Set("GetDiaphragm.SemiRigid", Attribute("TYPE") == "SEMIRIGID");
        if (item.Table == "LOADPATTERN" && Attribute("SELFWEIGHT") is string factor)
            Set("GetSelfWTMultiplier.SelfWTMultiplier", double.Parse(factor, CultureInfo.InvariantCulture));
        if (item.Table == "COMBO" && !item.Terms.IsEmpty)
        {
            int? type = Attribute("TYPE") switch
            {
                "Linear Add" => 0,
                "Envelope" => 1,
                "Absolute Add" => 2,
                "SRSS" => 3,
                "Range Add" => 4,
                _ => null
            };
            Set("GetTypeCombo.ComboType", type);
            Set("GetTypeOAPI.ComboType", type);
            foreach (string getter in new[] { "GetCaseList", "GetCaseList_1" })
            {
                Set(getter + ".NumberItems", item.Terms.Length);
                Set(getter + ".CName", item.Terms.Select(t => t.Name).ToImmutableArray());
                Set(getter + ".CNameType", item.Terms.Select(t => t.Kind == "LOADCASE" ? "LoadCase" : "LoadCombo").ToImmutableArray());
                Set(getter + ".SF", item.Terms.Select(t => t.Factor).ToImmutableArray());
            }
        }
        return fields.ToImmutable();
    }

    public static object Export(SourceCatalog catalog) => new
    {
        catalog.Status,
        catalog.SourceHash,
        catalog.ProgramVersion,
        Units = "m N Pa deg. Original records and attributes use N mm.",
        Objects = catalog.Objects.Select(item => new { Source = item, Interface = Interface(item), Values = Values(item) }),
        Definitions = catalog.Definitions.Select(item => new { Source = item, Interface = Interface(item), Values = Values(item) }),
        catalog.OtherRecords,
        catalog.Diagnostics
    };
}
