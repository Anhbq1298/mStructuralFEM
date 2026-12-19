using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Structural.Hosts.Desktop;

public sealed partial class PhysicalEditor
{
    private void ExportText()
    {
        var dialog = new SaveFileDialog { Filter = "ETABS text|*.e2k", DefaultExt = ".e2k" };
        if (dialog.ShowDialog(this) != true) return;
        var file = dialog.FileName;
        _ = Busy(async token =>
        {
            var model = session.Document;
            var export = await Task.Run(() => E2kExporter.Export(model, token: token), token);
            var report = Path.ChangeExtension(file, ".export.txt");
            await File.WriteAllTextAsync(file, export.Text, token);
            await File.WriteAllTextAsync(report, export.Report.ToString(), token);
            Status.Text = "Exported " + file;
            ReportWindow("Export report", export.Report.ToString()).ShowDialog();
        });
    }

    private void ImportText()
    {
        var dialog = new OpenFileDialog { Filter = "ETABS text|*.e2k" };
        if (dialog.ShowDialog(this) != true) return;
        var file = dialog.FileName;
        _ = Busy(async token =>
        {
            var (document, report) = await Task.Run(() =>
            {
                var import = E2kImporter.Import(File.ReadLines(file), token);
                return (new Session(import.Model, token: token) { LockAfterAnalysis = true }, import.Report);
            }, token);
            token.ThrowIfCancellationRequested();
            var editor = new PhysicalEditor(document, Path.GetFileName(file), solver);
            editor.Show();
            editor.ReportWindow("Import report", report.ToString()).ShowDialog();
        });
    }

    private void OpenDocument()
    {
        var dialog = new OpenFileDialog { Filter = ModelFiles.Filter };
        if (dialog.ShowDialog(this) == true) OpenFile(dialog.FileName);
    }

    private void OpenFile(string file) => _ = Busy(async token =>
    {
        var document = await Task.Run(() => new Session(ModelFiles.Read(file, token), token: token) { LockAfterAnalysis = true }, token);
        token.ThrowIfCancellationRequested();
        new PhysicalEditor(document, Path.GetFileName(file), solver) { destination = ModelFiles.IsNative(file) ? file : null }.Show();
    });

    /// <summary>Solves a file without editing it. Prepared version 1 files can be used only this way.</summary>
    private void OpenStudy()
    {
        var dialog = new OpenFileDialog { Filter = ModelFiles.Filter };
        if (dialog.ShowDialog(this) != true) return;
        var file = dialog.FileName;
        bool drift = analysis.SelectedIndex == 2;
        _ = Busy(async token =>
        {
            var study = await Task.Run(() => new StudyQuery(new BuildingReader(), solver).Read(file,
                model => CaseFactory.Study(model, 6, drift ? Tangent.StoryMass : Tangent.Elastic), token), token);
            new BuildingWindow(study, Path.GetFileName(file)) { Owner = this }.Show();
        });
    }

    private Window ReportWindow(string title, string content)
    {
        var text = new TextBox
        {
            Text = content, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new(0),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new(12)
        };
        AutomationProperties.SetName(text, title);
        var window = new Window
        {
            Title = title, Owner = this, Width = 560, Height = 480, Content = text, Resources = Resources,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        window.SetResourceReference(BackgroundProperty, "Pane");
        text.SetResourceReference(BackgroundProperty, "Pane");
        text.SetResourceReference(ForegroundProperty, "Ink");
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) window.Close();
        };
        window.Loaded += (_, _) => text.Focus();
        return window;
    }
}
