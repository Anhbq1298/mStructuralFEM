using Structural.Analysis.AnalysisCases;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using System.Windows;

namespace Structural.Hosts.Desktop;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ThemePreference.Apply();
        var solver = new BuildingAnalysis();
        if (UiTestHarness.FileName is { } file)
        {
            UiTestHarness.Start(this, file, solver);
            return;
        }
        MainWindow = new PhysicalEditor(new Session(BlankModel.Create()) { LockAfterAnalysis = true }, "Untitled", solver);
        MainWindow.Show();
    }
}
