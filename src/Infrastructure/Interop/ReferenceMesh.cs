using Structural.Core.Domain;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text.Json;
namespace Structural.Application.Interop;
// Explicit compatibility profile. Only resolved preprocessing inputs cross this boundary.
public static class ReferenceMesh
{
    public static Building ConvertModel(string text, string preparation)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(preparation));
        JsonElement Field(string key) => doc.RootElement.GetProperty(key);
        string hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(text)));
        if (Field("sourceHash").GetString() != hash) throw new InvalidDataException("Mesh belongs to a different source file.");
        var tables = new Dictionary<(string, string), Dictionary<string, string>>();
        var assignments = new Dictionary<(string, string, string), Dictionary<string, string>>();
        var stories = new List<(string name, double value)>();
        static double Number(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        var records = new List<SourceRecord>();
        var topology = new Dictionary<(string, string), string[]>();
        var origins = new Dictionary<(string, string, string), int>();
        int line = 0; bool si = false;
        foreach (var raw in File.ReadLines(text))
        {
            line++;
            if (!raw.StartsWith("  ")) continue;
            var a = Regex.Matches(raw, "\"([^\"]*)\"|[^\\s\"]+").Select(m => m.Value.Trim('"')).ToArray();
            if (a.Length < 2) continue;
            records.Add(new(line, a[0], [.. a.Skip(1)]));
            if (a[0] is "LINE" or "AREA") topology.Add((a[0], a[1]), a);
            if (a[0] == "UNITS") { si = a[1] == "N" && a[2] == "MM"; continue; }
            if (a[0] == "STORY") { stories.Add((a[1], Number(a[3]) / 1000)); continue; }
            bool assigned = a[0] is "LINEASSIGN" or "AREAASSIGN";
            if (!assigned && a[0] is not ("MATERIAL" or "FRAMESECTION" or "SHELLPROP")) continue;
            Dictionary<string, string> properties;
            if (assigned) { origins.Add((a[0], a[1], a[2]), line); properties = new(); assignments.Add((a[0], a[1], a[2]), properties); }
            else if (!tables.TryGetValue((a[0], a[1]), out properties!)) tables[(a[0], a[1])] = properties = new();
            for (int i = assigned ? 3 : 2; i + 1 < a.Length; i += 2) properties[a[i]] = a[i + 1];
            if (properties.ContainsKey("PROPMODI22") || properties.ContainsKey("PROPMODI33")) throw new InvalidDataException($"Line {line}: unsupported object stiffness modifier.");
        }
        if (!si || stories.Count == 0) throw new InvalidDataException("Require N MM with stories.");
        stories.Reverse(); double height = 0;
        var levels = stories.Select(s => new Story(s.name, height += s.value)).ToArray();
        var xyz = Field("coordinates"); var keys = Field("keys"); var masks = new int[xyz.GetArrayLength()];
        foreach (var r in Field("restrained").EnumerateArray()) { int d = r.GetInt32(); masks[d / 6] |= 1 << (d % 6); }
        var nodes = xyz.EnumerateArray().Select((p, i) => new FloorNode(i < keys.GetArrayLength() ? keys[i][0].GetString()! : $"mesh-{i + 1}", i < keys.GetArrayLength() ? keys[i][1].GetString()! : levels.MinBy(s => Math.Abs(s.Elevation - p[2].GetDouble()))!.Name, new(p[0].GetDouble(), p[1].GetDouble(), p[2].GetDouble()), masks[i])).ToArray();
        double Val(Dictionary<string, string> d, string key, double fallback = 1) => d.TryGetValue(key, out var value) ? Number(value) : fallback;
        Elastic Material(Dictionary<string, string> d)
        {
            var m = tables[("MATERIAL", d["MATERIAL"])];
            return new(Number(m["E"]) * 1e6, Val(m, "U", .2), Number(m["WEIGHTPERVOLUME"]) * 1e9);
        }
        var seen = new HashSet<(string, string, string)>();
        Dictionary<string, string> Assignment(string type, string id, string story, string section)
        {
            var key = (type, id, story); seen.Add(key);
            var props = assignments[key]; if (props["SECTION"] != section) throw new InvalidDataException("Section mismatch at " + id);
            return props;
        }
        var frames = Field("frames").EnumerateArray().Select((a, index) =>
        {
            string id = a[2].GetString()!, story = a[3].GetString()!, section = a[4].GetString()!;
            var props = Assignment("LINEASSIGN", id, story, section); var d = tables[("FRAMESECTION", section)];
            if (d["SHAPE"] != "Concrete Rectangular" || a[5].GetString() is not ("" or "M2I M3I")) throw new InvalidDataException("Unsupported frame profile " + id);
            var factors = new FrameFactors(Val(d, "AMOD"), Val(d, "JMOD"), Val(d, "I2MOD"), Val(d, "I3MOD"), Val(d, "A2MOD"), Val(d, "A3MOD"), Val(props, "ANG", 0) * Math.PI / 180, a[5].GetString() != "");
            return new Frame($"{id}@{story}/{index + 1}", a[0].GetInt32(), a[1].GetInt32(), Material(d), Number(d["B"]) / 1000, Number(d["D"]) / 1000, factors, section);
        }).ToArray();
        var panels = Field("triangles").EnumerateArray().Select((a, index) =>
        {
            string id = a[1].GetString()!, story = a[2].GetString()!, section = a[3].GetString()!;
            Assignment("AREAASSIGN", id, story, section);
            var d = tables[("SHELLPROP", section)];
            double Uniform(string prefix)
            {
                double v = Val(d, prefix + "11MOD");
                if (v != Val(d, prefix + "22MOD") || v != Val(d, prefix + "12MOD")) throw new InvalidDataException("Anisotropic modifier on " + id);
                return v;
            }
            double bending = d["MODELINGTYPE"] switch { "Membrane" => 0, "ShellThin" => Uniform("M"), _ => throw new InvalidDataException("Unsupported shell " + id) };
            var p = a[0]; if (p.GetArrayLength() != 3) throw new InvalidDataException("Expected T3.");
            return new WallTriangle($"{id}@{story}/{index + 1}", p[0].GetInt32(), p[1].GetInt32(), p[2].GetInt32(), Material(d), Number(d.GetValueOrDefault("SLABTHICKNESS") ?? d["WALLTHICKNESS"]) / 1000, Uniform("F"), bending, section);
        }).ToArray();
        if (seen.Count != assignments.Count) throw new InvalidDataException("Incomplete mesh coverage.");
        var eq = Field("eq").Deserialize<int[]>()!;
        var active = Enumerable.Range(0, eq.Length).Where(i => eq[i] >= 0).ToArray();
        var jointIds = nodes.Select((node, index) => (node, index)).ToDictionary(t => (t.node.Point, t.node.Story), t => t.index);
        var groupedFrames = frames.Select((f, i) => (f.Id, i)).ToLookup(t => t.Id[..t.Id.LastIndexOf('/')], t => t.i);
        var groupedPanels = panels.Select((f, i) => (f.Id, i)).ToLookup(t => t.Id[..t.Id.LastIndexOf('/')], t => t.i);
        var physical = assignments.Select(entry =>
        {
            var (kind, id, story) = entry.Key; bool isLine = kind == "LINEASSIGN";
            var topo = topology[(isLine ? "LINE" : "AREA", id)];
            int level = Array.FindIndex(levels, x => x.Name == story);
            int Joint(string point, string offset) => jointIds[(point, levels[level - int.Parse(offset)].Name)];
            int[] joints;
            if (isLine) joints = [Joint(topo[3], topo[5]), Joint(topo[4], "0")];
            else
            {
                int count = int.Parse(topo[3]);
                joints = Enumerable.Range(0, count).Select(i => Joint(topo[4 + i], topo[4 + count + i])).ToArray();
            }
            var elements = (isLine ? groupedFrames : groupedPanels)[id + "@" + story];
            return new PhysicalObject(id, story, topo[2], entry.Value["SECTION"], [.. joints], [.. elements], origins[entry.Key]);
        }).ToArray();
        var input = new AnalysisInput(hash, [.. levels], [.. Field("gravity").Deserialize<double[]>()!], [.. Field("mass").Deserialize<double[]>()!], [.. eq], [.. Field("regularized").Deserialize<int[]>()!.Select(i => active[i])], 1e-12, "T3/DKT, 2 m, nearest story, resolved gravity, no rigid offsets or MPC", [.. physical], [.. records]);
        return new([.. nodes], [.. frames], [.. panels], input);
    }
}
