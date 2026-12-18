using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Queries;
using Structural.Core.Domain;
using Structural.Design.DesignCodes;
using System.Globalization;
using System.Text.Json;

namespace Structural.Hosts.Cli;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0] == "--migrate")
            {
                NativeBuilding.Migrate(args[1], args[2]);
                Console.WriteLine("Migrated to physical document version 2.");
                return 0;
            }
            if (args.Length is 3 or 4 && args[0] is "--convert" or "--convert-v2")
            {
                string outputPath = Path.GetFullPath(args[2]);
                if (Path.GetFullPath(args[1]).Equals(outputPath, StringComparison.OrdinalIgnoreCase) ||
                    args.Length == 4 && Path.GetFullPath(args[3]).Equals(outputPath, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("Choose a separate destination for conversion.");
                }
                if (args[0] == "--convert-v2")
                {
                    var model = args.Length == 4
                        ? PhysicalMigration.FromVersionOne(ReferenceMesh.ConvertModel(args[1], args[3]))
                        : BuildingText.ParsePhysical(File.ReadLines(args[1]));
                    NativeBuilding.SavePhysical(outputPath, model);
                }
                else
                {
                    var building = args.Length == 4
                        ? ReferenceMesh.ConvertModel(args[1], args[3])
                        : BuildingText.Parse(File.ReadLines(args[1]));
                    NativeBuilding.Save(outputPath, building);
                }
                var loaded = NativeBuilding.Read(args[2]);
                Console.WriteLine($"Converted {loaded.Nodes.Length} nodes, {loaded.Frames.Length} frames, {loaded.Panels.Length} triangles.");
                return 0;
            }
            if (args.Length == 3 && args[0] == "--members")
            {
                if (!args[2].EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || Path.GetFullPath(args[1]).Equals(Path.GetFullPath(args[2]), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a separate CSV file.");
                var building = args[1].EndsWith(".e2k", StringComparison.OrdinalIgnoreCase) ? BuildingText.Parse(File.ReadLines(args[1])) : NativeBuilding.Read(args[1]);
                var members = MemberCatalog.Classify(building);
                using var output = new StreamWriter(args[2], false, new System.Text.UTF8Encoding(true));
                string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
                output.WriteLine("Family,Role,Label,Story,Section,SourceType,Orientation,Validation,Elements,ElementIndicesZeroBased");
                foreach (var m in members) output.WriteLine($"{m.Family},{m.Role},{Quote(m.Label)},{Quote(m.Story)},{Quote(m.Section)},{Quote(m.SourceType)},{m.Orientation},{m.Validation},{m.Elements},{Quote(string.Join(" ", m.ElementIndices))}");
                foreach (var group in members.GroupBy(m => (m.Family, m.Role, m.Validation))) Console.WriteLine($"{group.Key} {group.Count()} objects, {group.Sum(m => m.Elements)} elements");
                return 0;
            }
            if (args.Length < 2) throw new ArgumentException("Usage: mStructural.Cli <project.mstruct | model.e2k | file.mstructural | --sample> <result.json | sample.mstruct> [--results] [--mass] [--stability] [--modes N] [--limit-pa value] [--spectrum file.json]");
            if (args[0] == "--sample" && args.Length == 2) { ProjectFile.Save(args[1], Structure.Sample); return 0; }
            if (Path.GetFullPath(args[0]).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase) || !args[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a separate .json output.");
            object export;
            if (args[0].EndsWith(".e2k", StringComparison.OrdinalIgnoreCase) || args[0].EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase))
            {
                bool namedResults = false;
                string? spectrum = null; int count = 6; bool pd = false, stability = false; double? limit = null;
                for (int i = 2; i < args.Length; i++)
                {
                    switch (args[i])
                    {
                        case "--spectrum" when i + 1 < args.Length: spectrum = args[++i]; break;
                        case "--stability": stability = true; break;
                        case "--results":
                            namedResults = true;
                            break;
                        case "--mass": pd = true; break;
                        case "--modes" when i + 1 < args.Length: count = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        case "--limit-pa" when i + 1 < args.Length: limit = double.Parse(args[++i], CultureInfo.InvariantCulture); break;
                        default: throw new ArgumentException("Invalid building option: " + args[i]);
                    }
                }
                var study = new BuildingStudy(new BuildingAnalysis()).Read(args[0], pd, count, stability: stability);
                var building = study.Model;
                if (spectrum != null && Path.GetFullPath(spectrum).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choose a separate output file.");
                var peaks = spectrum == null ? null : ResponseSpectrum.Analyze(study.Result, JsonSerializer.Deserialize<Spectrum>(File.ReadAllText(spectrum), new JsonSerializerOptions { RespectRequiredConstructorParameters = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow }) ?? throw new InvalidDataException("Missing spectrum."));
                export = new { Units = "N, m, kg, rad, s, percent, Pa", study.StoryPDelta, building.Input?.SourceHash, building.Input?.DiagonalRatio, building.Nodes, Frames = building.Frames.Length, Triangles = building.Panels.Length, response = study.Result, SpectrumPeaks = peaks, LimitPa = limit, ElasticEndChecks = limit is double value ? ElasticScreen.Check(study, value) : null };
                if (namedResults)
                {
                    export = new { Analysis = export, Results = study.Result.Store };
                }
            }
            else
            {
                if (args.Length != 2) throw new ArgumentException("Analysis options require .e2k input.");
                var model = ProjectFile.Read(args[0]); var result = new Truss().Solve(model);
                export = new { Units = "m, N", Joints = model.Joints.Select(j => j.Id), Bars = model.Bars.Select(b => b.Id), result };
            }
            File.WriteAllText(args[1], JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
