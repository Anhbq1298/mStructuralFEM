using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;
using Xunit;

namespace Architecture;

public class LayerRules
{
    private const string Prefix = "mStructural.";
    private static readonly Dictionary<string, (string Directory, string[] Dependencies)> Projects = new()
    {
        ["Application"] = ("Application", ["Persistence", "Solver", "DesignCodes", "Meshing"]),
        ["Persistence"] = ("Application/Interop", ["Model", "Meshing", "Units"]),
        ["Model"] = ("Core/Domain", ["Diagnostics"]),
        ["Numerics"] = ("Core/Numerics", []),
        ["Diagnostics"] = ("Core/Diagnostics", []),
        ["Solver"] = ("Analysis/AnalysisCases", ["Model", "Numerics", "Elements", "Results", "Units"]),
        ["Desktop"] = ("Hosts/Desktop", ["Application", "Viewport"]),
        ["Cli"] = ("Hosts/Cli", ["Application"]),
        ["Viewport"] = ("Hosts/Viewport", ["Application"]),
        ["Elements"] = ("Analysis/Elements", ["Model"]),
        ["Results"] = ("Analysis/Results", ["Model"]),
        ["Meshing"] = ("Analysis/Meshing", ["Model", "Units"]),
        ["Units"] = ("Core/Units", []),
        ["DesignCodes"] = ("Design/DesignCodes", ["Results", "Model"])
    };

    private static string ProjectPath(string name) => $"{Projects[name].Directory}/{Prefix}{name}.csproj";

    [Fact]
    public void DirectReferencesMatchTheNativeGraph()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Projects");
        var files = Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories);
        var actual = files.Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'));
        Assert.Equal(Projects.Keys.Select(ProjectPath).Order(), actual.Order());
        foreach (var (name, project) in Projects)
        {
            var path = Path.Combine(root, ProjectPath(name));
            var xml = XDocument.Load(path);
            Assert.Equal("Structural." + project.Directory.Replace('/', '.'), xml.Descendants("RootNamespace").Single().Value);
            var references = xml.Descendants("ProjectReference")
                .Select(reference => Path.GetFullPath(reference.Attribute("Include")!.Value, Path.GetDirectoryName(path)!));
            var expected = project.Dependencies.Select(dependency => Path.GetFullPath(ProjectPath(dependency), root));
            Assert.Equal(expected.Order(), references.Order());
        }
    }

    [Fact]
    public void SolutionFoldersFollowTheSourceLayers()
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "mStructural.sln"));
        var projects = lines.Where(line => line.StartsWith("Project(", StringComparison.Ordinal))
            .Select(line => line.Split('"')).ToDictionary(fields => fields[7], fields => (Name: fields[3], Path: fields[5]));
        var parents = lines.SkipWhile(line => !line.Contains("GlobalSection(NestedProjects)"))
            .Skip(1).TakeWhile(line => !line.Contains("EndGlobalSection"))
            .Select(line => line.Trim().Split(" = ")).ToDictionary(pair => pair[0], pair => pair[1]);
        foreach (var (name, project) in Projects)
        {
            var entry = Assert.Single(projects, p => p.Value.Name == Prefix + name);
            Assert.Equal("src/" + ProjectPath(name), entry.Value.Path.Replace('\\', '/'));
            var layer = parents[entry.Key];
            Assert.Equal(project.Directory.Split('/').First(), projects[layer].Name);
            Assert.Equal("src", projects[parents[layer]].Name);
        }
    }

    public static IEnumerable<object[]> Assemblies => Projects.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void DependenciesPointDownward(string project)
    {
        var assembly = Assembly.Load(Prefix + project);
        var dependencies = new HashSet<string>();
        void Include(string name)
        {
            foreach (var child in Projects[name].Dependencies)
            {
                if (dependencies.Add(child))
                {
                    Include(child);
                }
            }
        }
        Include(project);
        Assert.DoesNotContain(project, dependencies);
        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            if (reference.Name is string name && name.StartsWith(Prefix, StringComparison.Ordinal))
            {
                Assert.Contains(name[Prefix.Length..], dependencies);
            }
        }
        var root = "Structural." + Projects[project].Directory.Replace('/', '.');
        var namespaces = assembly.GetTypes().Select(t => t.Namespace).OfType<string>()
            .Where(n => n.StartsWith("Structural", StringComparison.Ordinal)).Distinct().ToArray();
        Assert.NotEmpty(namespaces);
        Assert.All(namespaces, n => Assert.True(n == root || n.StartsWith(root + ".", StringComparison.Ordinal), n));

        var types = Types.InAssembly(assembly);
        var rule = project switch
        {
            "Desktop" => types.That().DoNotHaveName("Shell", "BuildingWindow", "PhysicalEditor").ShouldNot()
                .HaveDependencyOnAny("System.Windows.MessageBox", "System.Windows.Forms.MessageBox", "Wpf.Ui.Controls.MessageBox"),
            "Viewport" => types.ShouldNot().HaveDependencyOnAny("System.Windows.MessageBox", "System.Windows.Forms",
                "Wpf.Ui", "AvalonDock", "Fluent.Ribbon", "Structural.Hosts.Desktop"),
            _ => types.ShouldNot().HaveDependencyOnAny("System.Windows", "Wpf.Ui", "AvalonDock", "Fluent.Ribbon")
        };
        var result = rule.GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }
}
