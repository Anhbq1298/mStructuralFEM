using Structural.Application.Commands;
using Structural.Application.Queries;
using Structural.Core.Domain;
using System.IO;

namespace Structural.Hosts.Desktop;

/// <summary>Meshes the sample with bending shells, shows the report, solves it and captures the elements.</summary>
internal sealed class MeshExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var shells = Model.Definitions.ShellSections.Select(s => new DefineShellSection(s with { Modeling = ShellModelingType.ShellThick }));
        var error = await Editor.Document.Submit([.. shells, new DefineMesh(new(0.75))]);
        Require(error == null, error ?? "");
        var report = new ReportWindow(Window, "Mesh report", MeshSummary.Describe(Model));
        report.Show();
        await Task.Delay(300);
        UiTestHarness.CaptureWindow(report, Path.ChangeExtension(File, "Report.png"));
        report.Close();
        await Editor.Analysis.Run();
        var output = Editor.Document.Session.Output ?? throw new InvalidOperationException(Status);
        Require(!output.Study.Model.Quads.IsDefaultOrEmpty, "The mesh was not used.");
        var results = new BuildingWindow(output.Study, "Mesh preview") { Owner = Window };
        results.Show();
        await results.Capture(Path.ChangeExtension(File, "Members.Wall.png"));
        results.Close();
    }
}
