using Structural.Application.Interop.E2k;
using System.Windows.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Writes and reads back ETABS text, and checks that the report takes the focus.</summary>
internal sealed class ExchangeExercise(PhysicalEditor window, string file) : EditorExercise(window, file)
{
    public override async Task Run()
    {
        await Idle();
        var export = E2kExporter.Export(Model);
        var copy = E2kImporter.Import(export.Text.Split('\n'));
        Require(copy.Model.Frames.Length == Model.Frames.Length, "Exchange failed.");
        var report = new ReportWindow(Window, "Export report", export.Report.ToString());
        report.Show();
        await Task.Delay(300);
        Require(Keyboard.FocusedElement == report.Body, "Report did not take focus.");
        UiTestHarness.CaptureWindow(report, File);
        report.Close();
    }
}
