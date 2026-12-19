using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Core.Units;
using System.Collections.Immutable;

namespace Structural.Application.Interop.E2k;

/// <summary>Reads the structural records of an ETABS text file. Anything not used is listed in the report.</summary>
public static class E2kImporter
{
    public const double Gravity = SiUnits.StandardGravity;

    public static E2kImport Import(IEnumerable<string> lines, CancellationToken token = default)
    {
        var records = NativeBuilding.ReadSourceRecords(lines, token);
        var items = ImmutableArray.CreateBuilder<ExchangeItem>();
        static InvalidDataException Error(SourceRecord row, string message) => new($"MS1802 Line {row.Line} {row.Type}. {message}");
        var tables = records.ToLookup(r => r.Type);
        if (tables["UNITS"].ToArray() is not [{ Fields: [var force, var length, ..] }])
        {
            throw new InvalidDataException("MS1802 Expected one UNITS record with force and length.");
        }
        var units = E2kUnits.Find(force.ToUpperInvariant(), length.ToUpperInvariant());

        // Later rows extend earlier rows of the same name.
        Dictionary<string, (SourceRecord Row, Dictionary<string, string> Values)> Table(string type)
        {
            var result = new Dictionary<string, (SourceRecord, Dictionary<string, string>)>(StringComparer.Ordinal);
            foreach (var row in tables[type].Where(r => r.Fields is not [_, "STRAIN", ..]))
            {
                if (row.Fields.Length % 2 == 0) throw Error(row, "Expected a name and keyword pairs.");
                if (!result.TryGetValue(row.Fields[0], out var entry)) result.Add(row.Fields[0], entry = (row, new(StringComparer.Ordinal)));
                for (int i = 1; i < row.Fields.Length; i += 2)
                {
                    if (!entry.Item2.TryAdd(row.Fields[i], row.Fields[i + 1])) throw Error(row, $"Repeated {row.Fields[i]}.");
                }
            }
            return result;
        }
        static double? Value((SourceRecord Row, Dictionary<string, string> Values) entry, string key) =>
            entry.Values.TryGetValue(key, out var text) ? EtabsCatalog.Number(entry.Row, text) : null;
        static double Need((SourceRecord Row, Dictionary<string, string> Values) entry, string key) =>
            Value(entry, key) ?? throw Error(entry.Row, $"Missing {key}.");
        static double[]? Factors((SourceRecord Row, Dictionary<string, string> Values) entry, string[] keys) =>
            keys.Any(entry.Values.ContainsKey) ? [.. keys.Select(k => Value(entry, k) ?? 1)] : null;
        void Unused(string kind, string name, (SourceRecord Row, Dictionary<string, string> Values) entry, params IEnumerable<string> known)
        {
            var rest = entry.Values.Keys.Except(known).ToArray();
            if (rest.Length > 0) items.Add(new(name, kind, ExchangeOutcome.NotTransferred, "Ignored " + string.Join(", ", rest) + "."));
        }

        var rowsFromTop = tables["STORY"].ToArray();
        if (rowsFromTop.Length < 2 || EtabsCatalog.Optional(rowsFromTop[^1] with { Fields = rowsFromTop[^1].Fields.Insert(0, "") }, "ELEV") is not { } ground)
        {
            throw new InvalidDataException("MS1802 Expected stories from the top down, ending with a base elevation.");
        }
        var stories = new List<StoryDefinition>();
        double elevation = ground * units.MetresPerLength;
        foreach (var row in rowsFromTop.Reverse())
        {
            double height = stories.Count == 0 ? 0 : (EtabsCatalog.Optional(row with { Fields = row.Fields.Insert(0, "") }, "HEIGHT")
                ?? throw Error(row, "Missing HEIGHT.")) * units.MetresPerLength;
            elevation += height;
            stories.Add(new(new(row.Fields[0]), elevation, height));
            if (row.Fields.Length > 3)
            {
                items.Add(new(row.Fields[0], "Story", ExchangeOutcome.NotTransferred, "Ignored " + string.Join(' ', row.Fields.Skip(3)) + "."));
            }
        }
        var level = stories.Select((s, i) => (s.Id.Value, i)).ToDictionary(x => x.Value, x => x.i, StringComparer.Ordinal);

        var diaphragms = Table("DIAPHRAGM").Select(x => new DiaphragmDefinition(x.Key, x.Value.Values.GetValueOrDefault("TYPE")?.ToUpperInvariant() switch
        {
            "RIGID" => DiaphragmRigidity.Rigid,
            "SEMIRIGID" => DiaphragmRigidity.SemiRigid,
            _ => throw Error(x.Value.Row, "Expected TYPE RIGID or SEMIRIGID.")
        })).ToImmutableArray();
        var materials = new List<Material>();
        foreach (var curve in tables["MATERIAL"].Where(r => r.Fields is [_, "STRAIN", ..]).GroupBy(r => r.Fields[0], StringComparer.Ordinal))
        {
            items.Add(new(curve.Key, "Material", ExchangeOutcome.NotTransferred, $"User stress-strain curve with {curve.Count()} points."));
        }
        foreach (var (name, entry) in Table("MATERIAL"))
        {
            bool uniaxial = entry.Values.GetValueOrDefault("SYMTYPE") == "Uniaxial";
            if (uniaxial) items.Add(new(name, "Material", ExchangeOutcome.Mapped, "Uniaxial. The file has no Poisson ratio, so 0 is used."));
            double weight = Need(entry, "WEIGHTPERVOLUME") * units.UnitWeight;
            var kind = Enum.TryParse<MaterialKind>(entry.Values.GetValueOrDefault("TYPE"), out var parsed) ? parsed : MaterialKind.Other;
            materials.Add(new(new(name), kind, Need(entry, "E") * units.Stress, uniaxial ? Value(entry, "U") ?? 0 : Need(entry, "U"), weight, weight / Gravity,
                Value(entry, "FC") * units.Stress, Value(entry, "FY") * units.Stress, Value(entry, "FU") * units.Stress));
            Unused("Material", name, entry, "TYPE", "SYMTYPE", "WEIGHTPERVOLUME", "E", "U", "FC", "FY", "FU");
        }
        var frameSections = new Dictionary<string, FrameSection>(StringComparer.Ordinal);
        foreach (var (name, entry) in Table("FRAMESECTION"))
        {
            if (entry.Values.TryGetValue("SHAPE", out var shape) && shape != E2kSchema.Rectangle)
            {
                items.Add(new(name, "Frame section", ExchangeOutcome.NotTransferred, $"Shape {shape} is not supported."));
                continue;
            }
            var m = Factors(entry, E2kSchema.FrameModifiers);
            frameSections.Add(name, new RectangleSection(new(name), new(entry.Values.GetValueOrDefault("MATERIAL") ?? ""),
                Need(entry, "B") * units.MetresPerLength, Need(entry, "D") * units.MetresPerLength)
            {
                Modifiers = m == null ? null : new(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7])
            });
            Unused("Frame section", name, entry, ["SHAPE", "MATERIAL", "B", "D", .. E2kSchema.FrameModifiers]);
        }
        var shellSections = new Dictionary<string, ShellSection>(StringComparer.Ordinal);
        foreach (var (name, entry) in Table("SHELLPROP"))
        {
            string? type = entry.Values.GetValueOrDefault("PROPTYPE");
            if (type is not ("Slab" or "Wall") || !Enum.TryParse<ShellModelingType>(entry.Values.GetValueOrDefault("MODELINGTYPE"), out var modeling) ||
                entry.Values.GetValueOrDefault("SLABTYPE") is not (null or "Slab"))
            {
                items.Add(new(name, "Shell section", ExchangeOutcome.NotTransferred, $"Type {type} with these settings is not supported."));
                continue;
            }
            var material = new MaterialId(entry.Values.GetValueOrDefault("MATERIAL") ?? "");
            string key = type == "Wall" ? "WALLTHICKNESS" : "SLABTHICKNESS";
            double thickness = Need(entry, key) * units.MetresPerLength;
            var m = Factors(entry, E2kSchema.ShellModifiers);
            ShellSection section = type == "Wall" ? new WallSection(new(name), material, thickness, modeling)
                : new SlabSection(new(name), material, thickness, modeling);
            shellSections.Add(name, section with
            {
                Modifiers = m == null ? null : new(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9]),
                Distribution = entry.Values.GetValueOrDefault("ONEWAYLOADDIST") switch
                {
                    null => null,
                    "Yes" => GravityDistribution.OneWay,
                    "No" => null,
                    _ => throw Error(entry.Row, "Expected ONEWAYLOADDIST Yes or No.")
                }
            });
            Unused("Shell section", name, entry, ["PROPTYPE", "ONEWAYLOADDIST", "MATERIAL", "MODELINGTYPE", "SLABTYPE", key, .. E2kSchema.ShellModifiers]);
        }

        Dictionary<string, SourceRecord> Geometry(string type)
        {
            var result = new Dictionary<string, SourceRecord>(StringComparer.Ordinal);
            foreach (var row in tables[type])
            {
                if (row.Fields.IsEmpty || !result.TryAdd(row.Fields[0], row)) throw Error(row, "Missing or repeated label.");
            }
            return result;
        }
        var plan = Geometry("POINT");
        var points = new Dictionary<(string, int), PointObject>();
        ObjectId Node(string label, int story, SourceRecord source)
        {
            token.ThrowIfCancellationRequested();
            if (points.TryGetValue((label, story), out var point)) return point.Id;
            if (story < 0) throw Error(source, "A joint lies below the base.");
            if (!plan.TryGetValue(label, out var row)) throw Error(source, $"Unknown point {label}.");
            if (row.Fields.Length != 3) throw Error(row, "Expected X and Y. Joints off story levels are not supported.");
            point = new(ObjectId.New(), label, stories[story].Id, new(EtabsCatalog.Number(row, row.Fields[1]) * units.MetresPerLength,
                EtabsCatalog.Number(row, row.Fields[2]) * units.MetresPerLength, stories[story].Elevation)) { SourceLine = row.Line };
            points.Add((label, story), point);
            return point.Id;
        }
        IEnumerable<(SourceRecord Row, string Label, int Story)> Assigned(string type)
        {
            var seen = new HashSet<(string, int)>();
            foreach (var row in tables[type])
            {
                if (row.Fields.Length < 4 || row.Fields.Length % 2 != 0) throw Error(row, "Expected a label, story and keyword pairs.");
                if (!level.TryGetValue(row.Fields[1], out int story)) throw Error(row, $"Unknown story {row.Fields[1]}.");
                if (!seen.Add((row.Fields[0], story))) throw Error(row, "Repeated assignment.");
                yield return (row, row.Fields[0], story);
            }
        }
        // A setting shared by many objects is one line in the report.
        var ignored = new Dictionary<(string Kind, string Setting), List<string>>();
        void Ignored(SourceRecord row, string kind, params string[] known)
        {
            for (int i = 2; i + 1 < row.Fields.Length; i += 2)
            {
                if (known.Contains(row.Fields[i])) continue;
                var key = (kind, $"{row.Fields[i]} {row.Fields[i + 1]}");
                if (!ignored.TryGetValue(key, out var list)) ignored.Add(key, list = []);
                list.Add($"{row.Fields[0]} @ {row.Fields[1]}");
            }
        }

        var lines22 = Geometry("LINE");
        var frames = new List<FrameObject>();
        foreach (var (row, label, story) in Assigned("LINEASSIGN"))
        {
            if (!lines22.TryGetValue(label, out var shape) || shape.Fields.Length != 5 ||
                !Enum.TryParse<FrameRole>(shape.Fields[1], true, out var role) || !int.TryParse(shape.Fields[4], out int drop))
            {
                throw Error(row, $"Missing or unsupported line {label}.");
            }
            if (EtabsCatalog.Field(row, "SECTION") is not { } section || !frameSections.ContainsKey(section))
            {
                throw Error(row, "Unknown or unsupported section.");
            }
            double? cardinal = EtabsCatalog.Optional(row, "CARDINALPT");
            if (cardinal == null && role == FrameRole.Beam)
            {
                items.Add(new($"{label} @ {row.Fields[1]}", "Frame", ExchangeOutcome.Mapped, "No insertion point in the file. Centroid used."));
            }
            double? stations = EtabsCatalog.Optional(row, "MINNUMSTA");
            if (cardinal % 1 > 0 || stations % 1 > 0) throw Error(row, "Expected whole numbers for insertion point and stations.");
            var settings = new FrameAssignments(EtabsCatalog.Releases(row) ?? default, default, (int)(cardinal ?? 10),
                stations == null ? null : new((int)stations));
            double angle = (EtabsCatalog.Optional(row, "ANG") ?? 0) * Math.PI / 180;
            var frame = new FrameObject(ObjectId.New(), label, stories[story].Id, Node(shape.Fields[2], story - drop, row),
                Node(shape.Fields[3], story, row), new(section), null, angle == 0 ? null : new(Angle: angle))
            {
                SourceLine = row.Line,
                Assignments = settings == new FrameAssignments() ? null : settings,
                MassModifier = EtabsCatalog.Optional(row, "PROPMODM"),
                WeightModifier = EtabsCatalog.Optional(row, "PROPMODW")
            };
            var byId = new Dictionary<ObjectId, PointObject>
            {
                [frame.I] = points[(shape.Fields[2], story - drop)],
                [frame.J] = points[(shape.Fields[3], story)]
            };
            frames.Add(frame.Role(byId) == role ? frame : frame with { RoleOverride = role });
            Ignored(row, "Frame", "SECTION", "CARDINALPT", "MINNUMSTA", "RELEASE", "ANG", "PROPMODM", "PROPMODW");
        }
        var shapes = Geometry("AREA");
        var areas = new List<AreaObject>();
        foreach (var (row, label, story) in Assigned("AREAASSIGN"))
        {
            if (!shapes.TryGetValue(label, out var shape) || shape.Fields.Length < 3 || !int.TryParse(shape.Fields[2], out int n) ||
                n < 3 || shape.Fields.Length != 3 + 2 * n || shape.Fields[1] is not (E2kSchema.Floor or E2kSchema.Wall or E2kSchema.OldWall))
            {
                throw Error(row, $"Missing or unsupported area {label}.");
            }
            if (EtabsCatalog.Field(row, "SECTION") is not { } section || !shellSections.ContainsKey(section))
            {
                throw Error(row, "Unknown or unsupported section.");
            }
            var corners = Enumerable.Range(0, n).Select(i => int.TryParse(shape.Fields[3 + n + i], out int drop)
                ? Node(shape.Fields[3 + i], story - drop, row) : throw Error(shape, "Expected story offsets.")).ToImmutableArray();
            areas.Add(new(ObjectId.New(), label, stories[story].Id, corners, new(section),
                shape.Fields[1] == E2kSchema.Floor ? AreaRole.Floor : AreaRole.Wall)
            {
                SourceLine = row.Line,
                Diaphragm = EtabsCatalog.Field(row, "DIAPH"),
                Pier = EtabsCatalog.Field(row, "PIER"),
                Spandrel = EtabsCatalog.Field(row, "SPANDREL"),
                LocalAxisDegrees = EtabsCatalog.Optional(row, "ANG"),
                Modifiers = new(Mass: EtabsCatalog.Optional(row, "PROPMODM") ?? 1, Weight: EtabsCatalog.Optional(row, "PROPMODW") ?? 1)
            });
            Ignored(row, "Area", "SECTION", "DIAPH", "PIER", "SPANDREL", "ANG", "PROPMODM", "PROPMODW");
        }
        foreach (var (row, label, story) in Assigned("POINTASSIGN"))
        {
            _ = Node(label, story, row);
            points[(label, story)] = points[(label, story)] with
            {
                Restraints = EtabsCatalog.Locks(row) ?? Restraint.Free,
                Diaphragm = EtabsCatalog.Field(row, "DIAPH")
            };
            Ignored(row, "Point", "RESTRAINT", "DIAPH", "USERJOINT");
        }
        foreach (var ((kind, setting), owners) in ignored)
        {
            items.Add(new(owners.Count == 1 ? owners[0] : $"{owners.Count} objects", kind, ExchangeOutcome.NotTransferred, $"Ignored {setting}."));
        }

        var patterns = new List<LoadPattern>();
        foreach (var (name, entry) in Table("LOADPATTERN"))
        {
            string? type = entry.Values.GetValueOrDefault("TYPE");
            if (type == null) throw Error(entry.Row, "Missing TYPE.");
            var match = E2kSchema.Patterns.Where(p => p.Exact && p.Text == type).ToArray();
            if (match.Length == 0) items.Add(new(name, "Load pattern", ExchangeOutcome.Mapped, $"Type {type} read as Other."));
            patterns.Add(new(new(name), match.Length == 0 ? LoadPatternType.Other : match[0].Type, Value(entry, "SELFWEIGHT") ?? 0));
            Unused("Load pattern", name, entry, "TYPE", "SELFWEIGHT");
        }
        var gravity = patterns.FirstOrDefault(p => p.SelfWeightMultiplier > 0)
            ?? throw new InvalidDataException("MS1802 Expected a load pattern with a self-weight multiplier.");
        string[] known = ["PROGRAM", "UNITS", "STORY", "DIAPHRAGM", "MATERIAL", "FRAMESECTION", "SHELLPROP", "POINT", "LINE", "AREA",
            "POINTASSIGN", "LINEASSIGN", "AREAASSIGN", "LOADPATTERN", "MASSSOURCE", "MASSSOURCELOAD",
            "SHELLUNIFORMLOADSET", "LINELOAD", "AREALOAD", "LOADCASE", "COMBO",
            "GRIDSYSTEM", "GRID", "PDELTA"];
        foreach (var group in tables.Where(g => !known.Contains(g.Key)).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            items.Add(new($"{group.Count()} record(s)", group.Key, ExchangeOutcome.NotTransferred, "Record type is not read yet."));
        }
        var mass = tables["MASSSOURCE"].FirstOrDefault();
        var model = new PhysicalModel(DocVersion.New(), new([.. materials], [.. frameSections.Values], [.. shellSections.Values],
            [.. stories], [.. patterns], new(mass?.Fields[0] ?? "Element mass"))
        {
            Diaphragms = diaphragms.IsEmpty ? default : diaphragms,
            Grids = E2kGrids.Read(tables, units, items)
        }, gravity.Id, [.. points.Values], [.. frames], [.. areas]);
        var counts = new Dictionary<string, int>
        {
            ["Stories"] = stories.Count, ["Diaphragms"] = diaphragms.Length, ["Materials"] = materials.Count,
            ["Frame sections"] = frameSections.Count, ["Shell sections"] = shellSections.Count, ["Points"] = points.Count,
            ["Frames"] = frames.Count, ["Areas"] = areas.Count, ["Load patterns"] = patterns.Count
        };
        if (!model.Definitions.Grids.IsDefault) counts["Grid systems"] = model.Definitions.Grids.Length;
        model = E2kLoadReader.Read(model, tables, units, items, counts);
        model.Validate(token).ThrowIfInvalid();
        return new(model, new(counts.ToImmutableSortedDictionary(StringComparer.Ordinal), items.ToImmutable()));
    }
}
