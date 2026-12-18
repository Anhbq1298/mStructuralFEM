using Structural.Core.Domain;
using Structural.Core.Units;
using System.Globalization;
namespace Structural.Application.Interop;

public static class BuildingText
{
    // Strict profile for N, MM ETABS text. Reject unknown assignments before analysis.
    public static Building Parse(IEnumerable<string> lines) => ParseCore(lines, default, null);

    public static PhysicalModel ParsePhysical(IEnumerable<string> lines, CancellationToken token = default)
    {
        Definitions? definitions = null;
        var building = ParseCore(lines, token, value => definitions = value);
        var model = PhysicalMigration.FromVersionOne(building, token) with { Definitions = definitions! };
        model.Validate(token).ThrowIfInvalid();
        return model;
    }

    private static Building ParseCore(IEnumerable<string> lines, CancellationToken token, Action<Definitions>? publish)
    {
        token.ThrowIfCancellationRequested();
        string massName = "";
        var stories = new List<(string name, double dz)>();
        var points = new Dictionary<string, V3>();
        var materials = new Dictionary<string, Elastic>();
        var sections = new Dictionary<string, (string material, double b, double h)>();
        var walls = new Dictionary<string, (string material, double t)>();
        var members = new Dictionary<string, (string i, string j, int drop, string type)>();
        var areas = new Dictionary<string, (string i, string j)>();
        var supports = new Dictionary<(string, string), int>();
        var assignments = new List<(int line, string[] fields)>();
        var headers = new HashSet<string>();
        int line = 0;
        double Value(string s)
        {
            var x = double.Parse(s, CultureInfo.InvariantCulture);
            if (!double.IsFinite(x)) throw new InvalidDataException("Nonfinite input.");
            return x;
        }
        try
        {
            foreach (var raw in lines)
            {
                token.ThrowIfCancellationRequested();
                line++;
                if (string.IsNullOrWhiteSpace(raw) || raw.TrimStart().StartsWith('$')) continue;
                if (raw.Count(c => c == '"') % 2 != 0) throw new InvalidDataException("Unmatched quote.");
                var a = raw.Replace("\"", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                switch (a)
                {
                    case ["UNITS", "N", "MM"]:
                    case ["MASSSOURCE", _, "ISDEFAULT", "Yes", "INCLUDELATERALMASS", "Yes", "INCLUDEVERTICALMASS", "No", "INCLUDEADDEDMASS", "No", "INCLUDEELEMENTS", "Yes", "INCLUDELOADS", "No"]:
                    case ["LOADPATTERN", "SW", "TYPE", "Dead", "SELFWEIGHT", "1"]:
                    case ["PDELTA", "LOAD", "SW", "FACTOR", "1"]:
                        if (a[0] == "MASSSOURCE")
                        {
                            massName = a[1];
                        }
                        if (!headers.Add(a[0]))
                        {
                            throw new InvalidDataException("Duplicate setting.");
                        }
                        break;
                    case ["STORY", var name, "HEIGHT", var height] when Value(height) > 0: stories.Add((name, Value(height) / SiUnits.MillimetresPerMetre)); break;
                    case ["STORY", var baseName, "ELEV", "0"]: stories.Add((baseName, 0)); break;
                    case ["POINT", var id, var x, var y]: points.Add(id, new(Value(x) / SiUnits.MillimetresPerMetre, Value(y) / SiUnits.MillimetresPerMetre, 0)); break;
                    case ["MATERIAL", var mat, "E", var e, "U", var u, "WEIGHTPERVOLUME", var w]: materials.Add(mat, new(Value(e) * SiUnits.PascalsPerMegapascal, Value(u), Value(w) * SiUnits.CubicMillimetresPerCubicMetre)); break;
                    case ["FRAMESECTION", var sec, "MATERIAL", var m, "B", var b, "D", var h]: sections.Add(sec, (m, Value(b) / SiUnits.MillimetresPerMetre, Value(h) / SiUnits.MillimetresPerMetre)); break;
                    case ["SHELLPROP", var wall, "MATERIAL", var wm, "PROPTYPE", "Wall", "MODELINGTYPE", "Membrane", "WALLTHICKNESS", var t]: walls.Add(wall, (wm, Value(t) / SiUnits.MillimetresPerMetre)); break;
                    case ["LINE", var member, "COLUMN" or "BEAM" or "BRACE", var i, var j, "0" or "1"]: members.Add(member, (i, j, int.Parse(a[5]), a[2])); break;
                    case ["AREA", var area, "WALL", "4", var left, var right, var r, var l, "1", "1", "0", "0"] when left == l && right == r: areas.Add(area, (left, right)); break;
                    case ["POINTASSIGN", var p, var story, "RESTRAINT", ..] when a.Length > 4:
                        int mask = 0; foreach (var dof in a.Skip(4))
                        {
                            int d = Array.IndexOf(new[] { "UX", "UY", "UZ", "RX", "RY", "RZ" }, dof);
                            if (d < 0 || (mask & (1 << d)) != 0) throw new InvalidDataException("Invalid restraint.");
                            mask |= 1 << d;
                        }
                        supports.Add((p, story), mask); break;
                    case ["LINEASSIGN" or "AREAASSIGN", _, _, "SECTION", _]: assignments.Add((line, a)); break;
                    default: throw new InvalidDataException("Unsupported record or options: " + raw);
                }
            }
            if (headers.Count != 4 || stories.Count < 2 || stories[^1].dz != 0 || stories.SkipLast(1).Any(x => x.dz == 0)) throw new InvalidDataException("Require N MM, SW, lateral element mass, gravity factor and descending stories to elevation zero.");
            stories.Reverse(); double z = 0;
            var levels = new Dictionary<string, int>(); var elevations = new List<double>();
            foreach (var s in stories) { levels.Add(s.name, levels.Count); elevations.Add(z += s.dz); }
            var nodes = new List<FloorNode>(); var ids = new Dictionary<(string, string), int>();
            var objects = new List<PhysicalObject>(); var frames = new List<Frame>(); var panels = new List<WallTriangle>(); var seen = new HashSet<(string, string, string)>();
            int Node(string p, int s)
            {
                if (s < 0) throw new InvalidDataException("Below base.");
                var key = (p, stories[s].name);
                if (!ids.TryGetValue(key, out int n))
                {
                    n = nodes.Count; ids.Add(key, n);
                    nodes.Add(new(p, key.Item2, points[p] with { Z = elevations[s] }, supports.GetValueOrDefault(key)));
                }
                return n;
            }
            foreach (var entry in assignments)
            {
                token.ThrowIfCancellationRequested();
                line = entry.line; var a = entry.fields; int s = levels[a[2]];
                if (!seen.Add((a[0], a[1], a[2]))) throw new InvalidDataException("Duplicate assignment.");
                var label = a[1] + "@" + a[2];
                if (a[0] == "LINEASSIGN")
                {
                    var f = members[a[1]]; var section = sections[a[4]];
                    frames.Add(new(label, Node(f.i, s - f.drop), Node(f.j, s), materials[section.material], section.b, section.h, Section: a[4]));
                    objects.Add(new(a[1], a[2], f.type, a[4], [frames[^1].I, frames[^1].J], [frames.Count - 1], line));
                }
                else
                {
                    var wall = walls[a[4]]; var area = areas[a[1]];
                    int i = Node(area.i, s - 1), j = Node(area.j, s - 1), k = Node(area.j, s), l = Node(area.i, s);
                    objects.Add(new(a[1], a[2], "WALL", a[4], [i, j, k, l], [panels.Count, panels.Count + 1], line));
                    panels.Add(new(label + "/1", i, j, k, materials[wall.material], wall.t, Section: a[4]));
                    panels.Add(new(label + "/2", i, k, l, materials[wall.material], wall.t, Section: a[4]));
                }
            }
            if (nodes.Count == 0 || supports.Keys.Any(k => !ids.ContainsKey(k))) throw new InvalidDataException("Empty structure or unconnected restraint.");
            if (publish != null)
            {
                var namedMaterials = materials.Select(pair => new Material(new(pair.Key), MaterialKind.Other,
                    pair.Value.E, pair.Value.Nu, pair.Value.WeightDensity, pair.Value.WeightDensity / SiUnits.StandardGravity));
                var namedFrames = sections.Select(pair => new RectangleSection(new(pair.Key), new(pair.Value.material),
                    pair.Value.b, pair.Value.h));
                var namedWalls = walls.Select(pair => new WallSection(new(pair.Key), new(pair.Value.material),
                    pair.Value.t, ShellModelingType.Membrane));
                var namedStories = stories.Select((item, level) => new StoryDefinition(new(item.name), elevations[level], item.dz));
                publish(new([.. namedMaterials], [.. namedFrames], [.. namedWalls], [.. namedStories],
                    [new(new("SW"), LoadPatternType.Dead, 1)], new(massName)));
            }
            return new([.. nodes], [.. frames], [.. panels], Members: [.. objects]);
        }
        catch (Exception ex) when (ex is InvalidDataException or KeyNotFoundException or FormatException or ArgumentException or OverflowException)
        {
            throw new InvalidDataException($"Line {line}: {ex.Message}", ex);
        }
    }
}
