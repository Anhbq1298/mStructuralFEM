using Structural.Analysis.Results;
using Structural.Application.Interop;
using Structural.Core.Domain;
using Structural.Hosts.Desktop;

namespace Architecture;

/// <summary>Answers for the window requests of an editor, without any window.</summary>
internal sealed class FakeWindows : IEditorWindows
{
    public string? File { get; set; }
    public UnsavedChoice Choice { get; set; }
    public List<EditorStart> Opened { get; } = [];
    public List<(string Title, string Text)> Reports { get; } = [];
    public List<string> Studies { get; } = [];
    public List<string> Frames { get; } = [];

    public string? AskOpen(string filter) => File;

    public string? AskSave(string filter, string extension) => File;

    public UnsavedChoice AskUnsaved(string name) => Choice;

    public void Report(string title, string text) => Reports.Add((title, text));

    public void AskNewModel(Action<PhysicalModel> create) => create(BlankModel.Create());

    public (DocumentViewModel Document, IEditorWindows Windows) OpenEditor(EditorStart start)
    {
        Opened.Add(start);
        return (new DocumentViewModel(start, new OperationViewModel(), this, new(new ModelStore())), this);
    }

    public void OpenStudy(Study study, string title, bool modal) => Studies.Add(title);

    public List<ResultTablesViewModel> Tables { get; } = [];

    public void OpenTables(ResultTablesViewModel tables) => Tables.Add(tables);

    public bool ShowFrame(FrameInformationViewModel frame)
    {
        Frames.Add(frame.Identity);
        return true;
    }
}
