using Microsoft.Win32;
using Structural.Analysis.AnalysisCases;
using Structural.Analysis.Results;
using Structural.Application.Interop;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Opens real windows for one editor.</summary>
internal sealed class EditorWindows(PhysicalEditor owner, IBuildingSolver? solver = null, RecoveryStore? recovery = null) : IEditorWindows
{
    public string? AskOpen(string filter) => Ask(new OpenFileDialog { Filter = filter });

    public string? AskSave(string filter, string extension) => Ask(new SaveFileDialog { Filter = filter, DefaultExt = extension });

    private string? Ask(FileDialog dialog) => dialog.ShowDialog(owner) == true ? dialog.FileName : null;

    public UnsavedChoice AskUnsaved(string name)
    {
        var prompt = new UnsavedWindow(owner, name);
        prompt.ShowDialog();
        return prompt.Choice;
    }

    public void Report(string title, string text) => new ReportWindow(owner, title, text).ShowDialog();

    public void AskNewModel(Action<PhysicalModel> create) => owner.Dialogs.Open(FormRegistry.NewModel(create));

    public (DocumentViewModel Document, IEditorWindows Windows) OpenEditor(EditorStart start)
    {
        var editor = new PhysicalEditor(start, solver ?? throw new InvalidOperationException("No solver."), recovery);
        editor.Show();
        return (editor.Editor.Document, new EditorWindows(editor, solver, recovery));
    }

    public void OpenStudy(Study study, string title, bool modal)
    {
        var window = new BuildingWindow(study, title) { Owner = owner };
        if (modal) window.ShowDialog();
        else window.Show();
    }

    public void OpenTables(ResultTablesViewModel tables) => new ResultTablesWindow(owner, tables).Show();

    public bool ShowFrame(FrameInformationViewModel frame) => new FrameInformationWindow(owner, frame).ShowDialog() == true;
}
