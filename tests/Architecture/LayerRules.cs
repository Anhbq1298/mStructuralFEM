using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Xml.Linq;
using NetArchTest.Rules;
using Xunit;

namespace Architecture;

public class LayerRules
{
    [Fact]
    public void EngineeringViewsShareWorkstationTokens()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, ".agents")))
            root = root.Parent ?? throw new DirectoryNotFoundException();
        var desktop = Path.Combine(root.FullName, "src", "Presentation", "Desktop");
        var keys = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key";
        Dictionary<string, string> Palette(string name) =>
            XDocument.Load(Path.Combine(desktop, "Themes", name + ".xaml")).Root!.Elements()
                .ToDictionary(e => e.Attribute(keys)!.Value, e => e.Attribute("Color")!.Value);
        var light = Palette("Light");
        var dark = Palette("Dark");
        Assert.Equal(light.Keys.Order(), dark.Keys.Order());
        Assert.Equal(("#F5F6F8", "#FFFFFF"), (light["Chrome"], light["Pane"]));
        Assert.Equal(("#181A1E", "#22252A"), (dark["Chrome"], dark["Pane"]));
        foreach (var color in light.Values.Concat(dark.Values))
            Assert.Matches("^#[0-9A-F]{6}$", color);

        var local = from file in Directory.EnumerateFiles(Path.Combine(desktop, "Views"), "*.xaml", SearchOption.AllDirectories)
                    from element in XDocument.Load(file).Descendants()
                    from attribute in element.Attributes()
                    where attribute.Name.LocalName is "FontSize" or "FontFamily" or "FontWeight" or "Padding" or "Margin"
                        or "Width" or "Height" or "MinWidth" or "MinHeight" or "Foreground" or "Background" or "RowHeight"
                    where !attribute.Value.StartsWith('{') && attribute.Value is not ("Auto" or "*" or "Transparent")
                    select $"{Path.GetFileName(file)} {attribute}";
        Assert.Empty(local);
    }

    private const string Prefix = "mStructural.";
    private static readonly Dictionary<string, (string Directory, string Namespace, string[] Dependencies)> Projects = new()
    {
        ["Application"] = ("Application", "Structural.Application", ["Model", "Cases", "Meshing"]),
        ["Persistence"] = ("Infrastructure/Interop", "Structural.Application.Interop", ["Application", "Model", "Meshing", "Units"]),
        ["Model"] = ("Domain", "Structural.Core.Domain", ["Diagnostics", "Geometry"]),
        ["Numerics"] = ("Analysis/Numerics", "Structural.Core.Numerics", []),
        ["Diagnostics"] = ("Domain/Diagnostics", "Structural.Core.Diagnostics", []),
        ["Solver"] = ("Analysis/AnalysisCases", "Structural.Analysis.AnalysisCases", ["Cases", "Model", "Numerics", "Elements", "Results", "Units"]),
        ["Desktop"] = ("Presentation/Desktop", "Structural.Hosts.Desktop", ["API", "Application", "Persistence", "Solver", "Viewport"]),
        ["Cli"] = ("App/Cli", "Structural.Hosts.Cli", ["Application", "Persistence", "Solver", "DesignCodes"]),
        ["Viewport"] = ("Rendering/Viewport", "Structural.Hosts.Viewport", ["Model", "Results"]),
        ["Elements"] = ("Analysis/Elements", "Structural.Analysis.Elements", ["Model"]),
        ["Results"] = ("Analysis/Results", "Structural.Analysis.Results", ["Model"]),
        ["Meshing"] = ("Meshing", "Structural.Analysis.Meshing", ["Model", "Units"]),
        ["Units"] = ("Domain/Units", "Structural.Core.Units", []),
        ["DesignCodes"] = ("Design/DesignCodes", "Structural.Design.DesignCodes", ["Results", "Model"]),
        ["Geometry"] = ("Geometry", "Structural.Core.Domain", []),
        ["API"] = ("API", "Structural.Application.StructuralAPI", ["Application"]),
        ["Cases"] = ("Analysis/Cases", "Structural.Analysis.AnalysisCases", ["Model", "Results"])
    };

    private static string ProjectPath(string name) => $"{Projects[name].Directory}/{Prefix}{name}.csproj";

    [Theory]
    [InlineData("API")]
    [InlineData("Application")]
    [InlineData("Viewport")]
    [InlineData("Geometry")]
    public void InnerLayersDoNotPullInConcreteImplementations(string name)
    {
        var visited = new HashSet<string>();
        void Visit(string project)
        {
            if (!visited.Add(project))
            {
                return;
            }
            foreach (var dependency in Projects[project].Dependencies)
            {
                Visit(dependency);
            }
        }
        Visit(name);
        Assert.Empty(visited.Intersect(["Persistence", "Solver", "Desktop", "Cli", "DesignCodes"]));
        if (name == "Viewport")
        {
            Assert.DoesNotContain("Application", visited);
        }
        if (name == "Geometry")
        {
            Assert.Single(visited);
        }
    }

    [Fact]
    public void DirectReferencesMatchTheNativeGraph()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "ModuleProjects");
        var files = Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories);
        var actual = files.Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'));
        Assert.Equal(Projects.Keys.Select(ProjectPath).Order(), actual.Order());
        foreach (var (name, project) in Projects)
        {
            var path = Path.Combine(root, ProjectPath(name));
            var xml = XDocument.Load(path);
            Assert.Equal(project.Namespace, xml.Descendants("RootNamespace").Single().Value);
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

    [Theory]
    [InlineData("Desktop")]
    [InlineData("Viewport")]
    public void PresentationCannotCallElementOrNumericalKernels(string project)
    {
        var assembly = Assembly.Load(Prefix + project);
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(
            "Structural.Analysis.Elements", "Structural.Core.Numerics").GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("Results")]
    [InlineData("Cases")]
    public void ResultsCannotBeChanged(string project)
    {
        var types = Assembly.Load(Prefix + project).GetTypes().Where(t => t.IsPublic && t.Name != "Spectrum");
        foreach (var property in types.SelectMany(t => t.GetProperties()))
        {
            Assert.False(property.PropertyType.IsArray, $"{property.DeclaringType!.Name}.{property.Name} is an array.");
            Assert.True(property.SetMethod == null || property.SetMethod.ReturnParameter.GetRequiredCustomModifiers()
                .Contains(typeof(System.Runtime.CompilerServices.IsExternalInit)), $"{property.DeclaringType!.Name}.{property.Name} has a setter.");
        }
    }

    // The solver asks elements for capabilities. Naming a kind of element there would mean a change for every new one.
    [Fact]
    public void SolverNamesNoElementKind()
    {
        var kinds = Assembly.Load(Prefix + "Elements").GetTypes().Where(t => t.IsClass && t.GetInterface("IElement") != null).Select(t => t.FullName!).ToArray();
        Assert.True(kinds.Length >= 4);
        var result = Types.InAssembly(Assembly.Load(Prefix + "Solver")).ShouldNot().HaveDependencyOnAny(kinds).GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void ViewModelsCannotConstructWindowsOrControls()
    {
        var assembly = Assembly.Load(Prefix + "Desktop");
        var result = Types.InAssembly(assembly).That().HaveNameEndingWith("ViewModel")
            .ShouldNot().HaveDependencyOnAny("System.Windows.Window", "System.Windows.Controls",
                "Wpf.Ui.Controls", "Fluent.Ribbon").GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }

    /// <summary>Forms are put together in FormRegistry and App. A ViewModel names no view, also not inside a factory it passes on.</summary>
    [Fact]
    public void ViewModelsNameNoViews()
    {
        var desktop = Assembly.Load(Prefix + "Desktop");
        var views = ViewNames(desktop);
        Assert.Contains("Structural.Hosts.Desktop.NewModelView", views);
        Assert.Contains("Structural.Hosts.Desktop.BuildingWindow", views);
        Assert.Empty(ViewModelReferences.Find(desktop.Location, views.Append("Structural.Hosts.Desktop.FormDescriptor").ToHashSet()));
        // The rule itself: a factory in a lambda is found, in a ViewModel and in a base class.
        var forbidden = ViewNames(typeof(LayerRules).Assembly);
        forbidden.Add("Structural.Hosts.Desktop.FormDescriptor");
        string[] found = ViewModelReferences.Find(typeof(LayerRules).Assembly.Location, forbidden);
        Assert.Equal([$"{nameof(DescriptorViewModel)} names FormDescriptor", $"{nameof(LeakyViewModel)} names {nameof(SampleView)}", $"{nameof(LeakyViewModelBase)} names {nameof(SampleView)}"], found);
    }

    private static HashSet<string> ViewNames(Assembly assembly) =>
        [.. assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(FrameworkElement))).Select(t => t.FullName!)];

    /// <summary>Guides send readers to paths. A moved file must not leave a dead start point behind.</summary>
    [Fact]
    public void GuidesNameExistingPaths()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, ".agents"))) root = root.Parent ?? throw new DirectoryNotFoundException("No .agents folder above the tests.");
        string[] guides = [Path.Combine(root.FullName, "AGENTS.md"),
            .. new[] { ".agents", "src", "tests" }.SelectMany(folder => Directory.GetFiles(Path.Combine(root.FullName, folder), "*.md", SearchOption.AllDirectories))
                .Where(file => Path.GetFileName(file) is "AGENTS.md" or "SKILL.md")];
        Assert.True(guides.Length > 20);
        var dead = guides.SelectMany(file => Regex.Matches(File.ReadAllText(file), @"(?<![\w/.])(?:src|tests|docs|scripts|benchmarks)/[\w./-]*\w")
            .Select(match => match.Value).Where(path => !Path.Exists(Path.Combine(root.FullName, path)))
            .Select(path => $"{Path.GetRelativePath(root.FullName, file)}: {path}"));
        Assert.Empty(dead);
    }

    /// <summary>The editor window lays out controls. Edits, files and analysis go through its ViewModels.</summary>
    [Fact]
    public void EditorWindowHoldsNoModelWork()
    {
        var types = Types.InAssembly(Assembly.Load(Prefix + "Desktop")).That().HaveName("PhysicalEditor");
        Assert.Single(types.GetTypes());
        var result = types.ShouldNot().HaveDependencyOnAny("Structural.Application.Commands", "Structural.Application.Sessions", "Structural.Application.Queries",
            "Structural.Application.StructuralAPI", "Structural.Analysis.Results", "Structural.Analysis.Meshing", "Microsoft.Win32").GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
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
        var root = Projects[project].Namespace;
        var namespaces = assembly.GetTypes().Select(t => t.Namespace).OfType<string>()
            .Where(n => n.StartsWith("Structural", StringComparison.Ordinal)).Distinct().ToArray();
        Assert.NotEmpty(namespaces);
        Assert.All(namespaces, n => Assert.True(n == root || n.StartsWith(root + ".", StringComparison.Ordinal) ||
            project == "Persistence" && n == "Structural.Application.Queries", n));

        var types = Types.InAssembly(assembly);
        var rule = project switch
        {
            "Desktop" => types.That().DoNotHaveName("UnsavedWindow").ShouldNot()
                .HaveDependencyOnAny("System.Windows.MessageBox", "System.Windows.Forms.MessageBox", "Wpf.Ui.Controls.MessageBox"),
            "Viewport" => types.ShouldNot().HaveDependencyOnAny("System.Windows.MessageBox", "System.Windows.Forms",
                "Wpf.Ui", "AvalonDock", "Fluent.Ribbon", "Structural.Hosts.Desktop"),
            _ => types.ShouldNot().HaveDependencyOnAny("System.Windows", "Wpf.Ui", "AvalonDock", "Fluent.Ribbon")
        };
        var result = rule.GetResult();
        Assert.True(result.IsSuccessful, string.Join(", ", result.FailingTypeNames ?? []));
    }
}
