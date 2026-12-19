using Structural.Analysis.AnalysisCases;
using Structural.Application.Queries;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Windows;
using System.IO;
using Structural.Core.Domain;
namespace Structural.Hosts.Desktop;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var services = new ServiceCollection()
            .AddLogging(b => b.AddDebug())
            .AddSingleton<ISolver, Truss>()
            .AddTransient<Workspace>()
            .AddSingleton<IBuildingSolver, BuildingAnalysis>()
            .AddSingleton<IBuildingReader, BuildingReader>()
            .AddSingleton<StudyQuery>()
            .AddTransient<Shell>()
            .BuildServiceProvider();
        if (UiTestHarness.Active && UiTestHarness.FileName?.Contains("Blank") != true)
        {
            services.GetRequiredService<Shell>().Show();
            return;
        }
        var dark = UiTestHarness.Active ? UiTestHarness.Dark :
            File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "mStructural.Native", "dark"));
        Wpf.Ui.Appearance.ApplicationThemeManager.Apply(dark
            ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light);
        var solver = services.GetRequiredService<IBuildingSolver>();
        Shell? examples = null;
        void ShowExamples()
        {
            if (examples == null)
            {
                examples = services.GetRequiredService<Shell>();
                examples.Closed += (_, _) => examples = null;
                examples.Show();
            }
            else examples.Activate();
        }
        var editor = new PhysicalEditor(new Session(BlankModel.Create()) { LockAfterAnalysis = true }, "Untitled", dark, solver, ShowExamples);
        MainWindow = editor;
        if (UiTestHarness.FileName is { } file)
        {
            editor.Loaded += async (_, _) =>
            {
                try
                {
                    await editor.ExerciseBlank(file);
                    editor.Close();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                    Shutdown(1);
                }
            };
        }
        editor.Show();
    }
}
