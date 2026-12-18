using Structural;
using System.Text.Json;
try
{
    if (args.Length != 2) throw new ArgumentException("Usage: mStructural.Cli <project.mstruct | --sample> <result.json | sample.mstruct>");
    if (args[0] == "--sample") { ProjectFile.Save(args[1], Structure.Sample); return 0; }
    if (Path.GetFullPath(args[0]).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase) || !args[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Choose a separate .json output.");
    var model = ProjectFile.Read(args[0]);
    var result = new Truss().Solve(model);
    File.WriteAllText(args[1], JsonSerializer.Serialize(new { Units = "m, N", Joints = model.Joints.Select(j => j.Id), Bars = model.Bars.Select(b => b.Id), result }, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
