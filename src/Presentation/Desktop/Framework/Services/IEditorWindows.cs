using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Windows and file pickers that ViewModels may ask for. Tests supply their own answers.</summary>
internal interface IEditorWindows
{
    string? AskOpen(string filter);

    string? AskSave(string filter, string extension);

    UnsavedChoice AskUnsaved(string name);

    void Report(string title, string text);

    /// <summary>Asks for the size of a blank model and passes it on.</summary>
    void AskNewModel(Action<PhysicalModel> create);

    /// <summary>Opens another editor and returns it with the windows that belong to it.</summary>
    (DocumentViewModel Document, IEditorWindows Windows) OpenEditor(EditorStart start);

    void OpenStudy(Study study, string title, bool modal);

    /// <summary>Shows result tables beside the editor. The window disposes them when it closes.</summary>
    void OpenTables(ResultTablesViewModel tables);

    /// <summary>Returns true when the user wants to edit the frame.</summary>
    bool ShowFrame(FrameInformationViewModel frame);
}
