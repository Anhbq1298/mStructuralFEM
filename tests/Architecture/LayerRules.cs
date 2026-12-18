using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;
using Xunit;

namespace Architecture;

public class LayerRules
{
    [Fact]
    public void DirectReferencesMatchTheNativeGraph()
    {
        var graph = new Dictionary<string, string[]>
        {
            ["Diagnostics"] = [],
            ["Model"] = ["Diagnostics"],
            ["Numerics"] = [],
            ["Persistence"] = ["Model"],
            ["Solver"] = ["Model", "Numerics"],
            ["Application"] = ["Persistence", "Solver"],
            ["Desktop"] = ["Application"],
            ["Cli"] = ["Application"]
        };
        var directory = Path.Combine(AppContext.BaseDirectory, "Projects");
        var files = Directory.GetFiles(directory, "*.csproj");
        Assert.Equal(graph.Count, files.Length);
        foreach (var file in files)
        {
            var project = Path.GetFileNameWithoutExtension(file);
            const string prefix = "mStructural.";
            Assert.StartsWith(prefix, project);
            var expected = graph[project[prefix.Length..]].Select(name => prefix + name);
            var references = XDocument.Load(file).Descendants("ProjectReference")
                .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value));
            Assert.Equal(expected.Order(), references.Order());
        }
    }

    // The production projects share one namespace. Check compiled references, including transitive API use.
    [Theory]
    [InlineData("Diagnostics", "")]
    [InlineData("Model", "Diagnostics")]
    [InlineData("Numerics", "")]
    [InlineData("Persistence", "Diagnostics Model")]
    [InlineData("Solver", "Diagnostics Model Numerics")]
    [InlineData("Application", "Diagnostics Model Numerics Persistence Solver")]
    [InlineData("Cli", "Diagnostics Application Model Numerics Persistence Solver")]
    [InlineData("Desktop", "Diagnostics Application Model Numerics Persistence Solver")]
    public void DependenciesPointDownward(string project, string allowed)
    {
        const string prefix = "mStructural.";
        var assembly = Assembly.Load(prefix + project);
        var dependencies = allowed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            if (reference.Name is string name && name.StartsWith(prefix, StringComparison.Ordinal))
            {
                Assert.Contains(name[prefix.Length..], dependencies);
            }
        }

        var types = Types.InAssembly(assembly);
        var rule = project == "Desktop"
            ? types.That().DoNotHaveName("Shell", "BuildingWindow", "Scene", "PhysicalEditor").ShouldNot()
                .HaveDependencyOnAny("System.Windows.MessageBox", "System.Windows.Forms.MessageBox", "Wpf.Ui.Controls.MessageBox")
            : types.ShouldNot().HaveDependencyOnAny("System.Windows", "Wpf.Ui", "AvalonDock", "Fluent.Ribbon");
        var result = rule.GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }
}
