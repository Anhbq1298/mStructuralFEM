using Structural.Core.Domain;
using System.Collections.Immutable;
using System.Globalization;

namespace Structural.Application.Interop;

// Join by family + story + label. Mesh IDs and ETABS unique names are different namespaces.
public static class EtabsCatalog
{
    private static readonly HashSet<string> Tables = new(StringComparer.Ordinal)
    {
        "STORY", "GRIDSYSTEM", "GRID", "DIAPHRAGM", "MATERIAL", "REBARDEFINITION", "FRAMESECTION",
        "CONCRETESECTION", "SDSECTION", "SHELLPROP", "LINKPROP", "PANELZONE", "POINTSPRING",
        "LINESPRING", "AREASPRING", "PIERNAME", "SPANDRELNAME", "GROUP", "LOADPATTERN", "FUNCTION",
        "LOADCASE", "COMBO", "SHELLUNIFORMLOADSET", "MASSSOURCE", "MASSSOURCELOAD", "SEISMIC", "WIND",
        "WINDEXPOSURE", "TENDONSECTION", "PIERSECTION"
    };

    private static InvalidDataException Error(SourceRecord row, string message) =>
        new($"MS1701 Line {row.Line} {row.Type}. {message}");

    private static string? Field(SourceRecord row, string key, int start = 2)
    {
        for (int i = start; i + 1 < row.Fields.Length; i += 2)
        {
            if (row.Fields[i] == key) return row.Fields[i + 1];
        }
        return null;
    }

    private static double Number(SourceRecord row, string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n)
            ? n : throw Error(row, "Expected a finite number.");

    private static double? Optional(SourceRecord row, string key) =>
        Field(row, key) is string value ? Number(row, value) : null;

    private static bool? Flag(SourceRecord row, string key, int start = 2) =>
        Field(row, key, start)?.ToUpperInvariant() switch
        {
            "YES" => true,
            "NO" => false,
            null => null,
            _ => throw Error(row, $"Invalid {key}.")
        };

    private static Restraint? Locks(SourceRecord row)
    {
        if (Field(row, "RESTRAINT") is not string value) return null;
        var mask = Restraint.Free;
        foreach (string part in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            mask |= part switch
            {
                "UX" => Restraint.U1,
                "UY" => Restraint.U2,
                "UZ" => Restraint.U3,
                "RX" => Restraint.R1,
                "RY" => Restraint.R2,
                "RZ" => Restraint.R3,
                _ => throw Error(row, $"Unsupported restraint {part}.")
            };
        }
        return mask;
    }

    private static EndReleases? Releases(SourceRecord row)
    {
        if (Field(row, "RELEASE") is not string text) return null;
        var values = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        double? Read(string name) => values.Remove(name) ? 0 : null;
        EndFixity End(string end) => new(Read("P" + end), Read("V2" + end), Read("V3" + end),
            Read("T" + end), Read("M2" + end), Read("M3" + end));
        var release = new EndReleases(End("I"), End("J"));
        if (values.Count != 0) throw Error(row, "Unsupported release component.");
        return release;
    }

    private static SourceFrame Line(FrameObject frame, SourceRecord row, FrameRole role)
    {
        double? cardinal = Optional(row, "CARDINALPT");
        double? minimum = Optional(row, "MINNUMSTA");
        double? spacing = Optional(row, "MAXSTASPC");
        if (cardinal is < 1 or > 11 || cardinal % 1 > 0 || minimum is < 2 or > int.MaxValue ||
            minimum % 1 > 0 || spacing <= 0 || spacing != null && minimum != null)
        {
            throw Error(row, "Invalid insertion or station rule.");
        }
        return new(frame.I, frame.J, frame.Section, role, (int?)cardinal, Optional(row, "ANG"),
            spacing / 1000, (int?)minimum, Flag(row, "AUTOMESH"), Flag(row, "MESHATINTERSECTIONS"),
            Releases(row), Optional(row, "PROPMODM"), Optional(row, "PROPMODW"),
            Field(row, "PIER"), Field(row, "SPANDREL"));
    }

    private static ImmutableArray<SourceAttribute> Attributes(IEnumerable<SourceRecord> rows, int start)
    {
        var fields = ImmutableArray.CreateBuilder<SourceAttribute>();
        foreach (var row in rows)
        {
            for (int i = start; i + 1 < row.Fields.Length; i += 2)
            {
                fields.Add(new(row.Line, row.Fields[i], row.Fields[i + 1]));
            }
        }
        return fields.ToImmutable();
    }

    private static SourceDefinition Define(string table, string name, List<SourceRecord> records)
    {
        string? Text(string key) => records.Select(r => Field(r, key, 1)).FirstOrDefault(v => v != null);
        double? Value(string key)
        {
            foreach (var row in records)
            {
                if (Field(row, key, 1) is string value) return Number(row, value);
            }
            return null;
        }
        SourceSection? section = null;
        SourceMaterial? material = null;
        var terms = ImmutableArray.CreateBuilder<SourceTerm>();
        if (table is "FRAMESECTION" or "SHELLPROP")
        {
            var modifiers = new SectionModifiers(Value("AMOD"), Value("A2MOD"), Value("A3MOD"),
                Value("JMOD"), Value("I2MOD"), Value("I3MOD"), Value("F11MOD"), Value("F22MOD"),
                Value("F12MOD"), Value("M11MOD"), Value("M22MOD"), Value("M12MOD"), Value("V13MOD"),
                Value("V23MOD"), Value("MMOD"), Value("WMOD"));
            section = new(Text("MATERIAL") ?? Text("CONCMATERIAL"), Text("SHAPE") ?? Text("PROPTYPE"),
                Text("MODELINGTYPE"), Value("B") / 1000, Value("D") / 1000,
                (Value("SLABTHICKNESS") ?? Value("WALLTHICKNESS")) / 1000, modifiers);
        }
        if (table == "MATERIAL")
        {
            material = new(Text("TYPE"), Value("E") * 1e6, Value("U"), Value("A"),
                Value("WEIGHTPERVOLUME") * 1e9, Value("FC") * 1e6, Value("FY") * 1e6, Value("FU") * 1e6);
        }
        foreach (var row in records)
        {
            if (table == "COMBO" && row.Fields.Length > 1 && row.Fields[1] is "LOADCASE" or "LOADCOMBO")
            {
                if (row.Fields is not [_, _, var target, "SF", var scale])
                    throw Error(row, "Unknown combination term structure.");
                terms.Add(new(row.Line, row.Fields[1], target, Number(row, scale)));
            }
            if (table == "MASSSOURCELOAD" && row.Fields is [_, var pattern, var factor])
                terms.Add(new(row.Line, "LOADPAT", pattern, Number(row, factor)));
        }
        return new(table, name, [.. records], table == "MASSSOURCELOAD" ? [] : Attributes(records, 1),
            section, material, terms.ToImmutable());
    }

    public static SourceCatalog Build(PhysicalModel model, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var input = model.Imported?.Input ?? throw new InvalidDataException("MS1700 No prepared input.");
        var records = input.SourceRecords;
        if (records.IsDefaultOrEmpty || records.Where(r => r.Type == "UNITS").ToArray() is not
            [{ Fields: ["N", "MM", ..] }])
        {
            throw new InvalidDataException("MS1700 Expected N MM source records.");
        }
        var definitions = ImmutableArray.CreateBuilder<SourceDefinition>();
        var objects = ImmutableArray.CreateBuilder<SourceObject>();
        var diagnostics = ImmutableArray.CreateBuilder<string>();
        var other = ImmutableArray.CreateBuilder<SourceRecord>();
        var assigned = new Dictionary<(string, string, string), List<SourceRecord>>();
        var geometry = new Dictionary<(string, string), SourceRecord>();
        var tables = new Dictionary<(string, string), List<SourceRecord>>();
        foreach (var row in records)
        {
            token.ThrowIfCancellationRequested();
            var f = row.Fields;
            if (row.Type is "POINTASSIGN" or "LINEASSIGN" or "AREAASSIGN" or "LINELOAD" or "AREALOAD" or "POINTLOAD")
            {
                if (f.Length < 4) throw Error(row, "Incomplete object record.");
                string kind = row.Type.StartsWith("LINE", StringComparison.Ordinal) ? "LINE" :
                    row.Type.StartsWith("POINT", StringComparison.Ordinal) ? "POINT" : "AREA";
                var key = (kind, f[0], f[1]);
                if (!assigned.TryGetValue(key, out var list)) assigned.Add(key, list = []);
                list.Add(row);
            }
            else if (row.Type is "POINT" or "LINE" or "AREA")
            {
                if (f.Length == 0 || !geometry.TryAdd((row.Type, f[0]), row)) throw Error(row, "Invalid topology key.");
            }
            else if (Tables.Contains(row.Type) && f.Length > 0)
            {
                var key = (row.Type, f[0]);
                if (!tables.TryGetValue(key, out var list)) tables.Add(key, list = []);
                list.Add(row);
            }
            else other.Add(row);
        }
        foreach (var (key, list) in tables)
        {
            definitions.Add(Define(key.Item1, key.Item2, list));
        }
        var points = model.Points.ToDictionary(p => p.Id);
        var connections = PointConnectivity.Enumerate(model, token).ToLookup(e => e.Point, e => e.Connection);
        var materials = model.Definitions.FrameSections.ToDictionary(s => s.Id, s => s.Material.Value);
        var shells = model.Definitions.ShellSections.ToDictionary(s => s.Id, s => s.Material.Value);
        foreach (var item in model.Points.Cast<StructuralObject>().Concat(model.Frames).Concat(model.Areas))
        {
            token.ThrowIfCancellationRequested();
            string kind = item is FrameObject ? "LINE" : item is PointObject ? "POINT" : "AREA";
            string story = item.Story.Value;
            assigned.Remove((kind, item.Label, story), out var entries);
            geometry.TryGetValue((kind, item.Label), out var topology);
            if (entries == null && topology == null && item is PointObject) continue;
            entries ??= [];
            var assignments = entries.Where(r => r.Type == kind + "ASSIGN").ToArray();
            if (item is not PointObject && assignments.Length != 1)
            {
                throw new InvalidDataException($"MS1701 Expected one assignment for {kind} {item.Label} on {story}.");
            }
            foreach (var source in assignments)
            {
                if (source.Fields.Length % 2 != 0) throw Error(source, "Missing assignment value.");
            }
            var assignment = assignments.FirstOrDefault();
            SourceFrame? frame = null;
            SourceArea? area = null;
            SourcePoint? point = null;
            string? material = null;
            if (item is FrameObject member)
            {
                var row = assignment!;
                if (Field(row, "SECTION") != member.Section.Value) throw Error(row, "Frame section mismatch.");
                material = materials[member.Section];
                frame = Line(member, row, member.Role(points));
            }
            else if (item is AreaObject shell)
            {
                var row = assignment!;
                if (Field(row, "SECTION") != shell.Section.Value) throw Error(row, "Area section mismatch.");
                material = shells[shell.Section];
                string? diaphragm = Field(row, "DIAPH");
                var diaphragmRow = diaphragm == null ? null : tables.GetValueOrDefault(("DIAPHRAGM", diaphragm))?.FirstOrDefault();
                var section = tables.GetValueOrDefault(("SHELLPROP", shell.Section.Value))?.FirstOrDefault();
                area = new(shell.Corners, shell.Section, shell is WallObject, diaphragm,
                    diaphragmRow == null ? null : Field(diaphragmRow, "TYPE", 1),
                    Field(row, "PIER"), Field(row, "SPANDREL"), Optional(row, "ANG"),
                    Field(row, "OBJMESHTYPE"), Flag(row, "ADDRESTRAINT"), Field(row, "CARDINALPOINT"),
                    Flag(row, "TRANSFORMSTIFFNESSFOROFFSETS"), Optional(row, "PROPMODM"), Optional(row, "PROPMODW"),
                    section == null ? null : Flag(section, "ONEWAYLOADDIST", 1));
            }
            else if (item is PointObject joint)
            {
                point = new(joint.Position, assignments.Select(Locks).FirstOrDefault(x => x != null),
                    assignments.Select(r => Flag(r, "USERJOINT")).FirstOrDefault(x => x != null),
                    assignments.Select(r => Field(r, "DIAPH")).FirstOrDefault(x => x != null))
                {
                    Connections = connections[joint.Id].ToImmutableArray()
                };
                if (point.Restraints != null && point.Restraints != joint.Restraints)
                    throw Error(assignment!, "Point restraints differ from the model.");
            }
            var loads = ImmutableArray.CreateBuilder<SourceLoad>();
            foreach (var load in entries.Where(r => r.Type.EndsWith("LOAD", StringComparison.Ordinal)))
            {
                if (load.Type == "AREALOAD" && load.Fields is [_, _, "TYPE", "UNIFLOADSET", var set])
                {
                    if (!tables.TryGetValue(("SHELLUNIFORMLOADSET", set), out var source))
                        throw Error(load, $"Unknown load set {set}.");
                    foreach (var component in source)
                    {
                        if (component.Fields is not [_, "LOADPAT", var pattern, "VALUE", var raw])
                            throw Error(component, "Invalid load set.");
                        loads.Add(new(load.Line, component.Line, set, pattern, "GRAV", null, Number(component, raw) * 1e6));
                    }
                }
                else if (load.Type is "LINELOAD" or "AREALOAD" && Field(load, "TYPE") == "UNIFF" &&
                    Field(load, "LC") is string pattern && Field(load, "DIR") is string direction &&
                    Field(load, "FVAL") is string value)
                {
                    double q = Number(load, value);
                    loads.Add(new(load.Line, null, null, pattern, direction, frame == null ? null : q * 1000,
                        area == null ? null : q * 1e6));
                }
                else diagnostics.Add($"Line {load.Line} {load.Type} retained as source fields only.");
            }
            foreach (var group in loads.GroupBy(l => (l.Pattern, l.Direction)).Where(g => g.Count() > 1))
            {
                diagnostics.Add($"{item.Label} / {story} {group.Key.Pattern} has multiple loads at lines {string.Join(", ", group.Select(l => l.Line))}.");
            }
            if (topology != null) entries.Insert(0, topology);
            objects.Add(new(item.Id, item.Label, story, assignment == null ? null : Field(assignment, "UNIQUENAME"),
                assignment == null ? null : Field(assignment, "GUID"), material, point, frame, area,
                loads.ToImmutable(), [.. entries], Attributes(assignments, 2)));
        }
        if (assigned.Count != 0) throw Error(assigned.First().Value[0], "No matching physical object.");
        var linked = objects.SelectMany(o => o.Records).Select(r => r.Line).ToHashSet();
        foreach (var row in geometry.Values.Where(r => !linked.Contains(r.Line))) other.Add(row);
        var program = records.FirstOrDefault(r => r.Type == "PROGRAM");
        return new(input.SourceHash, program == null ? null : Field(program, "VERSION", 1),
            objects.ToImmutable(), definitions.ToImmutable(), other.ToImmutable(), diagnostics.ToImmutable());
    }
}
