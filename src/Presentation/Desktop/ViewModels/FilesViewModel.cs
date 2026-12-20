using CommunityToolkit.Mvvm.Input;
using Structural.Analysis.AnalysisCases;
using Structural.Application.Interop;
using Structural.Application.Interop.E2k;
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
    private readonly IBuildingSolver solver;
    private readonly IEditorWindows windows;

    public FilesViewModel(DocumentViewModel document, AnalysisViewModel analysis, OperationViewModel operation, IBuildingSolver solver, IEditorWindows windows)
    {
        this.document = document;
        this.analysis = analysis;
        this.operation = operation;
        this.solver = solver;
        this.windows = windows;
        AsyncRelayCommand Command(Func<Task> action) => new(action, () => operation.IsIdle);
        NewModel = new("NewModel", "New Model", "", () => new NewModelView(), c => new NewModelViewModel(c, m => windows.OpenEditor(Start(m, "Untitled"))), true, 340);
        NewCommand = new RelayCommand(() => windows.Open(NewModel), () => operation.IsIdle);
        OpenCommand = Command(() => windows.AskOpen(ModelFiles.Filter) is { } file ? Open(file) : Task.CompletedTask);
        ImportCommand = Command(() => windows.AskOpen(Text) is { } file ? Import(file) : Task.CompletedTask);
        ExportCommand = Command(() => windows.AskSave(Text, ".e2k") is { } file ? Export(file) : Task.CompletedTask);
        StudyCommand = Command(() => windows.AskOpen(ModelFiles.Filter) is { } file ? Study(file) : Task.CompletedTask);
        BuildingExampleCommand = Command(() => Open(Path.Combine(AppContext.BaseDirectory, "ThreeStory.e2k")));
        TrussExampleCommand = new RelayCommand(() => windows.OpenEditor(Start(TrussModel.Example(), "Space truss")), () => operation.IsIdle);
        operation.Changed += () =>
        {
            foreach (var command in new IRelayCommand[] { NewCommand, OpenCommand, ImportCommand, ExportCommand, StudyCommand, BuildingExampleCommand, TrussExampleCommand }) command.NotifyCanExecuteChanged();
        };
    }

    public FormDescriptor NewModel { get; }
    public IRelayCommand NewCommand { get; }
    public IRelayCommand OpenCommand { get; }
    public IRelayCommand ImportCommand { get; }
    public IRelayCommand ExportCommand { get; }
    public IRelayCommand StudyCommand { get; }
    public IRelayCommand BuildingExampleCommand { get; }
    public IRelayCommand TrussExampleCommand { get; }

    private static EditorStart Start(PhysicalModel model, string name, string? destination = null, CancellationToken token = default) =>
        new(new Session(model, token: token) { LockAfterAnalysis = true }, name, destination);

    /// <summary>Opens a file in a new window. Only a native file is saved back in place.</summary>
    public Task Open(string file) => operation.Run(async token =>
    {
        var start = await Task.Run(() => Start(ModelFiles.Read(file, token), Path.GetFileName(file), ModelFiles.IsNative(file) ? file : null, token), token);
        token.ThrowIfCancellationRequested();
        windows.OpenEditor(start);
    });

    public Task Import(string file) => operation.Run(async token =>
    {
        var (start, report) = await Task.Run(() =>
        {
            var import = E2kImporter.Import(File.ReadLines(file), token);
            return (Start(import.Model, Path.GetFileName(file), token: token), import.Report);
        }, token);
        token.ThrowIfCancellationRequested();
        windows.OpenEditor(start).Windows.Report("Import report", report.ToString());
    });

    public Task Export(string file) => operation.Run(async token =>
    {
        var model = document.Model;
        var export = await Task.Run(() => E2kExporter.Export(model, token: token), token);
        await File.WriteAllTextAsync(file, export.Text, token);
        await File.WriteAllTextAsync(Path.ChangeExtension(file, ".export.txt"), export.Report.ToString(), token);
        operation.Status = "Exported " + file;
        windows.Report("Export report", export.Report.ToString());
    });

    /// <summary>Solves a file without editing it. Prepared version 1 files can be used only this way.</summary>
    public Task Study(string file) => operation.Run(async token =>
    {
        bool drift = analysis.IsStoryPDelta;
        var study = await Task.Run(() => new StudyQuery(new BuildingReader(), solver).Read(file,
            model => CaseFactory.Study(model, 6, drift ? Tangent.StoryMass : Tangent.Elastic), token), token);
        windows.OpenStudy(study, Path.GetFileName(file), false);
    });
}
