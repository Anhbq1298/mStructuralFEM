using Structural;
using System.IO;
using System.Text.Json;
foreach(var method in new[]{"off","mass"}){
var run=await new Solver().Run(Design.Sample() with{settings=new Settings(modes:"3",pdMethod:method)},false,new Progress<string>(Console.WriteLine),default);
File.WriteAllText($"csharp-{method}.json",run.modal!.Value.GetRawText());
File.WriteAllText($"csharp-shapes-{method}.json",JsonSerializer.Serialize(run.shapes));
}
