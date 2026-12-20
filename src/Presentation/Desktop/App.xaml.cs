using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using System.IO;
using System.Windows;

namespace Structural.Hosts.Desktop;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ThemePreference.Apply();
        // Resolve BasedOn against the installed Fluent styles before adding our overrides.
        Resources.MergedDictionaries.Add(new()
        {
            Source = new Uri("pack://application:,,,/mStructural.Desktop;component/Themes/Controls.xaml")
        });
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += PreferencesChanged;
        var solver = new BuildingAnalysis();
        if (UiTestHarness.FileName is { } file)
        {
            UiTestHarness.Start(this, file, solver);
            return;
        }
        var recovery = new RecoveryStore(Path.Combine(ThemePreference.Folder, "Recovery"));
        var editor = new PhysicalEditor(new(new Session(BlankModel.Create()) { LockAfterAnalysis = true }, "Untitled"), solver, recovery);
        MainWindow = editor;
        editor.Show();
        if (recovery.Abandoned().Count > 0) editor.Dialogs.Open(Recovery(editor, solver, recovery));
    }

    private void PreferencesChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (UiTestHarness.Active) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (ThemePreference.Mode == "System") ThemePreference.Apply();
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= PreferencesChanged;
        base.OnExit(e);
    }

    internal static FormDescriptor Recovery(PhysicalEditor editor, IBuildingSolver solver, RecoveryStore store) =>
        new("Recovery", "Recover Unsaved Models", "", () => new RecoveryView(),
            c => new RecoveryViewModel(c, store, start => new EditorWindows(editor, solver, store).OpenEditor(start).Document), Width: 480);
}
