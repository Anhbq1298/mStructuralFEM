using CommunityToolkit.Mvvm.Input;
using Structural.Analysis.AnalysisCases;
using Structural.Application.Files;
using Structural.Application.Queries;
using Structural.Application.Sessions;
using Structural.Core.Domain;
using System.IO;

namespace Structural.Hosts.Desktop;

/// <summary>Opens other documents, exchanges ETABS text and opens read-only studies.</summary>
internal sealed class FilesViewModel
{
    private const string Text = "ETABS text|*.e2k";
    private readonly DocumentViewModel document;
    private readonly AnalysisViewModel analysis;
    private readonly OperationViewModel operation;
    private readonly ModelDocuments files;
    private readonly StudyQuery studies;
    private readonly IEditorWindows windows;

    public FilesViewModel(DocumentViewModel document, AnalysisViewModel analysis, OperationViewModel operation, ModelDocuments files, StudyQuery studies, IEditorWindows windows)
    {
        this.document = document;
        this.analysis = analysis;
        this.operation = operation;
        this.files = files;
        this.studies = studies;
        this.windows = windows;
        AsyncRelayCommand Command(Func<Task> action) => new(action, () => operation.IsIdle);
        NewCommand = new RelayCommand(() => windows.AskNewModel(m => windows.OpenEditor(Start(new(m, "Untitled", null)))), () => operation.IsIdle);
        OpenCommand = Command(() => windows.AskOpen(files.Filter) is { } file ? Open(file) : Task.CompletedTask);
        ImportCommand = Command(() => windows.AskOpen(Text) is { } file ? Import(file) : Task.CompletedTask);
        ExportCommand = Command(() => windows.AskSave(Text, ".e2k") is { } file ? Export(file) : Task.CompletedTask);
        StudyCommand = Command(() => windows.AskOpen(files.Filter) is { } file ? Study(file) : Task.CompletedTask);
        BuildingExampleCommand = Command(() => Open(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
        TrussExampleCommand = new RelayCommand(() => windows.OpenEditor(Start(new(TrussModel.Example(), "Space truss", null))), () => operation.IsIdle);
        operation.Changed += () =>
        {
            foreach (var command in new IRelayCommand[] { NewCommand, OpenCommand, ImportCommand, ExportCommand, StudyCommand, BuildingExampleCommand, TrussExampleCommand }) command.NotifyCanExecuteChanged();
        };
    }

    public IRelayCommand NewCommand { get; }
    public IRelayCommand OpenCommand { get; }
    public IRelayCommand ImportCommand { get; }
    public IRelayCommand ExportCommand { get; }
    public IRelayCommand StudyCommand { get; }
    public IRelayCommand BuildingExampleCommand { get; }
    public IRelayCommand TrussExampleCommand { get; }

    private static EditorStart Start(OpenedModel opened, CancellationToken token = default) =>
        new(new Session(opened.Model, token: token) { LockAfterAnalysis = true }, opened.Name, opened.Destination);

    /// <summary>Opens a file in a new window.</summary>
    public Task Open(string file) => operation.Run(async token =>
    {
        var start = await Task.Run(() => Start(files.Open(file, token), token), token);
        token.ThrowIfCancellationRequested();
        windows.OpenEditor(start);
    });

    public Task Import(string file) => operation.Run(async token =>
    {
        var (start, report) = await Task.Run(() =>
        {
            var (opened, report) = files.Import(file, token);
            return (Start(opened, token), report);
        }, token);
        token.ThrowIfCancellationRequested();
        windows.OpenEditor(start).Windows.Report("Import report", report);
    });

    public Task Export(string file) => operation.Run(async token =>
    {
        var model = document.Model;
        string report = await Task.Run(() => files.Export(file, model, token), token);
        operation.Status = "Exported " + file;
        windows.Report("Export report", report);
    });

    /// <summary>Solves a file without editing it. Prepared version 1 files can be used only this way.</summary>
    public Task Study(string file) => operation.Run(async token =>
    {
        bool drift = analysis.IsStoryPDelta;
        var study = await Task.Run(() => studies.Read(file,
            model => CaseFactory.Study(model, 6, drift ? Tangent.StoryMass : Tangent.Elastic), token), token);
        windows.OpenStudy(study, Path.GetFileName(file), false);
    });
}
