using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Application.Queries;
using Structural.Core.Domain;
using Structural.Design.DesignCodes;
using System.Globalization;
using System.Text.Json;

namespace Structural.Hosts.Cli;

internal static class Program
{
    private static void WriteNew(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
        writer.Write(text);
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 4 && args[0] == "--attach-etabs")
            {
                NativeBuilding.AttachSource(args[1], args[2], args[3]);
                Console.WriteLine("Attached ETABS source properties to a new physical model.");
                return 0;
            }
            if (args.Length is 3 or 5 && args[0] == "--export-e2k")
            {
                if (!args[2].EndsWith(".e2k", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a new .e2k destination.");
                var units = args.Length == 5 ? E2kUnits.Find(args[3].ToUpperInvariant(), args[4].ToUpperInvariant()) : E2kUnits.NewtonMetre;
                var e2k = E2kExporter.Export(NativeBuilding.ReadPhysical(args[1]), units);
                WriteNew(args[2], e2k.Text);
                WriteNew(Path.ChangeExtension(args[2], ".export.txt"), e2k.Report.ToString());
                Console.Write(e2k.Report);
                return 0;
            }
            if (args.Length == 3 && args[0] == "--import-e2k")
            {
                if (File.Exists(args[2])) throw new ArgumentException("Choose a new destination.");
                var import = E2kImporter.Import(File.ReadLines(args[1]));
                NativeBuilding.SavePhysical(args[2], import.Model);
                Console.Write(import.Report);
                return 0;
            }
            if (args.Length == 3 && args[0] == "--properties")
            {
                if (!args[2].EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Choose a new .json destination.");
                var catalog = EtabsCatalog.Build(NativeBuilding.ReadPhysical(args[1]));
                var bytes = JsonSerializer.SerializeToUtf8Bytes(Etabs22.Export(catalog), SnapshotEncoding.CreateOptions());
                using var output = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write);
                output.Write(bytes);
                Console.WriteLine($"{catalog.Objects.Length} source objects, {catalog.Definitions.Length} definitions.");
                foreach (var message in catalog.Diagnostics) Console.WriteLine(message);
                return 0;
            }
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
            if (args.Length < 2) throw new ArgumentException("Usage: mStructural.Cli <model.e2k | file.mstructural | old.mstruct | --sample> <result.json | sample.mstructural> [--cases batch.json] [--results] [--mass] [--stability] [--modes N] [--limit-pa value] [--spectrum file.json]");
            if (args[0] == "--sample" && args.Length == 2) { NativeBuilding.SavePhysical(args[1], TrussModel.Example()); return 0; }
            if (Path.GetFullPath(args[0]).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase) || !args[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a separate .json output.");
            object export;
            if (args[0].EndsWith(".e2k", StringComparison.OrdinalIgnoreCase) || args[0].EndsWith(".mstructural", StringComparison.OrdinalIgnoreCase) || args.Length > 2)
            {
                if (args.Length == 4 && args[2] == "--cases")
                {
                    if (Path.GetFullPath(args[3]).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Choose a separate batch output.");
                    }
                    var options = SnapshotEncoding.CreateOptions();
                    options.WriteIndented = true;
                    var batch = JsonSerializer.Deserialize<CaseBatch>(File.ReadAllBytes(args[3]), options)
                        ?? throw new InvalidDataException("Missing case batch.");
                    var runner = new CaseRegistry(new BuildingAnalysis());
                    var results = runner.Run(BuildingStudy.Load(args[0]), batch);

                    File.WriteAllText(args[1], JsonSerializer.Serialize(results, options));
                    return 0;
                }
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
                var building = BuildingStudy.Load(args[0]);
                var stiffness = pd ? Tangent.StoryMass : Tangent.Elastic;
                var check = stability ? StabilityCheck.StorySway : StabilityCheck.None;
                IAnalysisCase selected = CaseFactory.Study(building, count, stiffness, check);
                if (spectrum != null)
                {
                    if (Path.GetFullPath(spectrum).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Choose a separate output file.");
                    }
                    if (!building.Patterns.IsDefaultOrEmpty && !building.Patterns[0].Joints.IsEmpty)
                    {
                        throw new NotSupportedException("MS1603 A spectrum run does not add joint forces yet.");
                    }
                    var function = JsonSerializer.Deserialize<Spectrum>(File.ReadAllText(spectrum), SnapshotEncoding.CreateOptions())
                        ?? throw new InvalidDataException("Missing spectrum.");
                    selected = new ResponseSpectrumCase("Spectrum", count, function, stiffness, check);
                }
                var response = selected.Execute(new BuildingAnalysis(), building, default);
                var study = new Structural.Analysis.Results.Study(building, response.Response, pd);
                var peaks = response.Peaks;
                export = new { Units = "N, m, kg, rad, s, percent, Pa", study.StoryPDelta, building.Input?.SourceHash, building.Input?.DiagonalRatio, building.Nodes, Frames = building.Frames.Length, Triangles = building.Panels.Length, response = study.Result, SpectrumPeaks = peaks, LimitPa = limit, ElasticEndChecks = limit is double value ? ElasticScreen.Check(study, value) : null };
                if (namedResults)
                {
                    export = new { Analysis = export, Results = study.Result.Store };
                }
            }
            else
            {
                export = TrussReport.Run(args[0]);
            }
            File.WriteAllText(args[1], JsonSerializer.Serialize(export, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
