using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Core.Domain;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Globalization;
using Xunit;

public class BrowserParity
{
    static double[] Numbers(JsonElement e) => e.EnumerateArray().Select(x => x.GetDouble()).ToArray();
    static double Mac(double[] x, double[] y)
    {
        double Dot(double[] a, double[] b) => a.Zip(b, (u, v) => u * v).Sum();
        return Math.Pow(Dot(x, y), 2) / (Dot(x, x) * Dot(y, y));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OfflineAgainstNative(bool pd)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var source = Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k");
        var reference = JsonSerializer.Deserialize<JsonElement>(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, pd ? "BrowserMass.json" : "Browser.json")));
        JsonElement Get(string key) => reference.GetProperty(key);
        Assert.Equal(Get("input_sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(source))));
        Assert.Equal(pd ? "pdelta" : "linear", Get("kind").GetString()); var model = BuildingText.Parse(File.ReadLines(source));
        var r = new BuildingAnalysis().Solve(model, 6, storyPDelta: pd);
        Assert.Equal(Get("nodes").GetInt32(), model.Nodes.Length);
        Assert.Equal(Get("frames").GetInt32(), model.Frames.Length);
        Assert.Equal(Get("triangles").GetInt32(), model.Panels.Length);
        Assert.Equal(Get("free_dofs").GetInt32(), model.Nodes.Sum(j => 6 - int.PopCount(j.Restraints)));
        Assert.Equal(Get("mass_kg").GetDouble(), r.MassKg.Sum(), 8);
        Assert.Equal(Get("gravity").GetProperty("applied_N").GetDouble(), r.WeightN, 7);
        var map = model.Nodes.Select((j, i) => (j, i)).ToDictionary(t => (t.j.Point, t.j.Story), t => t.i);
        var report = new StringBuilder();
        report.AppendLine(("# Offline browser vs .NET 10 native\n\nThreeStory.e2k · linear gravity · P-Delta off · lateral element mass · 2 m browser mesh target · T3 membrane. Both runs have 16 nodes, 24 frames, 6 triangles and 72 free DOFs. The browser applies 1e-12 diagonal regularization. Native uses none.\n").Replace("linear gravity · P-Delta off", pd ? "gravity · mass-based P-Delta" : "linear gravity · P-Delta off"));
        report.AppendLine($"Input SHA-256 `{Get("input_sha256").GetString()}`\n");
        report.AppendLine("## Reactions\n\nGlobal axes, base moments about the origin. Each row compares signed values.\n\nLocation | Component | Browser | Native | Absolute difference\n---|---|---:|---:|---:");
        double maxForce = 0, maxMoment = 0;
        void Compare(string label, double[] expected, double[] actual)
        {
            Assert.Equal(6, expected.Length);
            for (int d = 0; d < 6; d++)
            {
                double b = expected[d] * 1000, a = actual[d], err = Math.Abs(a - b);
                if (d < 3) maxForce = Math.Max(maxForce, err); else maxMoment = Math.Max(maxMoment, err);
                string component = new[] { "FX N", "FY N", "FZ N", "MX N·m", "MY N·m", "MZ N·m" }[d];
                report.AppendLine($"{label} | {component} | {b:G13} | {a:G13} | {err:G5}");
                Assert.InRange(err, 0, 1e-6 + 1e-6 * Math.Abs(b));
            }
        }
        var supports = Get("supports");
        Compare("Base", Numbers(supports.GetProperty("total")), [.. r.Base]);
        var matched = new HashSet<int>();
        foreach (var support in supports.GetProperty("support_nodes").EnumerateArray())
        {
            var p = Numbers(support.GetProperty("xyz_m"));
            int i = model.Nodes.Select((j, i) => (j, i)).Single(t => (t.j.Position - new V3(p[0], p[1], p[2])).Length() < 1e-9).i;
            Assert.True(matched.Add(i)); Assert.Equal(63, model.Nodes[i].Restraints);
            Compare(model.Nodes[i].Point, Numbers(support.GetProperty("reaction")), [.. r.Reactions[(6 * i)..(6 * i + 6)]]);
        }
        Assert.Equal(model.Nodes.Count(j => j.Restraints != 0), matched.Count);
        report.AppendLine($"\nLargest absolute differences including base totals are {maxForce:G5} N and {maxMoment:G5} N·m.\n");
        report.AppendLine("## Modes\n\nMAC uses mass-weighted horizontal translations matched by point and story. Each pair must have a unique match. Participation is percent of active mass or polar inertia about the active mass centroid.\n\nBrowser → native | Browser T (s) | Native T (s) | ΔT absolute (s) | MAC | UX browser / native | UY browser / native | RZ browser / native | Native residual\n---|---:|---:|---:|---:|---:|---:|---:|---:");
        var used = new HashSet<int>(); double peak = 0, periodError = 0;
        for (int j = 0; j < 6; j++)
        {
            var shape = Get("shapes")[j]; var mode = Get("modes")[j];
            var ids = shape.GetProperty("keys").EnumerateArray().Select(pair => map[(pair[0].GetString()!, pair[1].GetString()!)]).ToArray();
            Assert.Equal(model.Nodes.Length, ids.Distinct().Count());
            for (int i = 0; i < ids.Length; i++)
            {
                var pos = Numbers(Get("coordinates")[i]);
                Assert.True((model.Nodes[ids[i]].Position - new V3(pos[0], pos[1], pos[2])).Length() < 1e-9);
            }
            double[] Vector(Func<int, int, double> get) => ids.SelectMany((id, i) => new[] { get(i, 0) * Math.Sqrt(r.MassKg[id]), get(i, 1) * Math.Sqrt(r.MassKg[id]) }).ToArray();
            var target = Vector((i, d) => shape.GetProperty("uv")[i][d].GetDouble());
            var mac = r.Modes.Select(m => Mac(target, Vector((i, d) => m.Shape[ids[i] * 6 + d]))).ToArray();
            int match = Array.IndexOf(mac, mac.Max());
            Assert.True(used.Add(match)); Assert.InRange(mac[match], .999999, 1.00000001);
            var native = r.Modes[match]; double period = mode.GetProperty("period").GetDouble();
            Assert.InRange(Math.Abs(native.Period / period - 1), 0, 1e-6);
            periodError = Math.Max(periodError, Math.Abs(native.Period - period));
            var pairs = Numbers(mode.GetProperty("participation")).Zip(native.Participation, (a, b) =>
            {
                peak = Math.Max(peak, Math.Abs(a - b)); return $"{a:G9} / {b:G9}";
            }).ToArray();
            Assert.Equal(3, pairs.Length);
            report.AppendLine($"{j + 1} → {match + 1} | {period:G14} | {native.Period:G14} | {Math.Abs(period - native.Period):G5} | {mac[match]:F9} | {string.Join(" | ", pairs)} | {native.Residual:G4}");
        }
        report.AppendLine($"\nSix-mode cumulative participation is {r.Modes.Sum(m => m.Participation[0]):F4}% UX and {r.Modes.Sum(m => m.Participation[1]):F4}% UY. Do not assume six modes are sufficient for spectral demand.");
        Assert.InRange(peak, 0, .001);
        report.AppendLine($"\nMaximum period difference {periodError:G5} s. Maximum participation difference {peak:G5} percentage points.\n\nRegression thresholds are 1e-6 absolute plus 1e-6 relative for reactions in SI, 1e-6 relative for periods, MAC ≥ 0.999999 and 0.001 percentage points for participation. This comparison covers one synthetic model and six distinct modes. It does not validate full building exports, nonlinear response or design codes.");
        if (Verification.TestHost.ReportPath is string file)
        {
            File.WriteAllText(pd ? Path.ChangeExtension(file, "mass.md") : file, report.ToString());
        }
    }
}
