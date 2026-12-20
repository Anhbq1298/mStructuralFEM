using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Structural.Analysis.AnalysisCases;
using Structural.Application.Queries;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Chooses and runs a case, shows its summary and the lock that results put on the model.</summary>
internal sealed class AnalysisViewModel : ObservableObject
{
    private const string NoResult = "No analysis for this revision";
    private static readonly string[] GravityStudies = ["Gravity", "Gravity + 6 modes", "P-Delta + 6 modes"];
    private const string All = "All cases and combinations";
    private readonly DocumentViewModel document;
    private readonly FormContext context;
    private readonly OperationViewModel operation;
    private readonly IBuildingSolver solver;
    private readonly IEditorWindows windows;
    private string[] names = [];
    private string selected = GravityStudies[1];
    private string summary = NoResult;

    public AnalysisViewModel(DocumentViewModel document, OperationViewModel operation, FormContext context, IBuildingSolver solver, IEditorWindows windows)
    {
        this.document = document;
        this.context = context;
        this.operation = operation;
        this.solver = solver;
        this.windows = windows;
        RunCommand = new AsyncRelayCommand(Run, () => operation.IsIdle && HasElements);
        ResultsCommand = new RelayCommand(ShowResults, () => operation.IsIdle && HasResults);
        TablesCommand = new RelayCommand(ShowTables, () => operation.IsIdle && HasResults);
        UnlockCommand = new RelayCommand(Unlock, () => IsLocked);
        CheckCommand = new AsyncRelayCommand(Check, () => operation.IsIdle);
        MeshReportCommand = new AsyncRelayCommand(MeshReport, () => operation.IsIdle);
        operation.Changed += ShowState;
        context.LockChanged += ShowLock;
        Refresh();
    }

    public string[] Cases { get; private set; } = GravityStudies;
    public IAsyncRelayCommand RunCommand { get; }
    public IRelayCommand ResultsCommand { get; }
    public IRelayCommand TablesCommand { get; }
    public IRelayCommand UnlockCommand { get; }
    public IAsyncRelayCommand CheckCommand { get; }
    public IAsyncRelayCommand MeshReportCommand { get; }
    public bool IsLocked => document.Session.Locked;
    public bool HasResults => document.Session.Output is { } output && output.Version == document.Model.Version;
    private bool HasElements => document.Model.Frames.Length + document.Model.Areas.Length > 0;
    public string RunHint => HasElements ? "Run" : "Draw a member or area before analysis.";

    /// <summary>The story P-Delta study is chosen. Opening a file as a study uses the same method.</summary>
    public bool IsStoryPDelta => selected == GravityStudies[2];

    public string? Selected
    {
        get => selected;
        set
        {
            // The list clears its choice when its items are replaced.
            if (value != null) SetProperty(ref selected!, value);
        }
    }

    public string Summary
    {
        get => summary;
        private set => SetProperty(ref summary, value);
    }

    /// <summary>Lists the linear static and modal cases of the model after the gravity studies, and one entry for all of them.</summary>
    public void Refresh()
    {
        names = document.Model.WithNames().Definitions.Cases is { IsDefault: false } cases
            ? [.. cases.Where(c => c.Options is LinearStaticOptions or ModalOptions).Select(c => c.Name)] : [];
        string[] items = [.. GravityStudies, .. names.Select(n => "Case " + n), .. names.Length > 0 ? [All] : Array.Empty<string>()];
        if (!Cases.SequenceEqual(items))
        {
            Cases = items;
            if (!items.Contains(selected)) selected = GravityStudies[0];
            OnPropertyChanged(nameof(Cases));
            OnPropertyChanged(nameof(Selected));
        }
        ShowState();
    }

    public Task Run() => operation.Run(async token =>
    {
        operation.Status = "Running preview analysis\u2026";
        Summary = NoResult;
        int index = Array.IndexOf(Cases, selected);
        var analyze = document.Api.Analyze;
        var run = index < GravityStudies.Length ? analyze.RunGravity(solver, index == 0 ? 0 : 6, index == 2, token)
            : index == GravityStudies.Length + names.Length ? analyze.RunAll(solver, token)
            : analyze.RunCase(solver, names[index - GravityStudies.Length], token);
        if (await run is not { } output)
        {
            operation.Status = "The model changed or another run started, so these results were dropped. Run again.";
            return;
        }
        int skipped = output.Run.Skipped.Length;
        operation.Status = "Preview complete. Open Results for the shape or Result Tables for the numbers." +
            (skipped == 0 ? "" : $" {skipped} cases cannot run yet. The tables say why.");
    });

    private Task Check() => operation.Run(async token =>
    {
        var model = document.Model;
        await Task.Run(() => model.Validate(token).ThrowIfInvalid(), token);
        operation.Status = "Physical object checks passed. Stability requires a separate analysis.";
    });

    private Task MeshReport() => operation.Run(async token =>
    {
        var model = document.Model;
        string text = await Task.Run(() => MeshSummary.Describe(model, token), token);
        operation.Status = "The mesh is ready.";
        windows.Report("Mesh report", text);
    });

    private void Unlock()
    {
        document.Session.Unlock();
        operation.Status = "Unlocked. The results stay until the next edit, which makes them stale.";
    }

    private void ShowResults()
    {
        if (document.Session.Output is { } result && HasResults)
        {
            windows.OpenStudy(result.Study, $"{document.Name} \u00B7 snapshot {result.Version.Value.ToString("N")[..8]}", true);
        }
    }

    private void ShowTables()
    {
        if (HasResults) windows.OpenTables(new(document.Api.Results.Tables(), document, context.Units, windows));
    }

    private void ShowState()
    {
        Summary = document.Session.Output?.Study.Result is { } result
            ? $"Base FZ  {result.Base[2] / 1000:N3} kN{(result.Modes.Length == 0 ? "" : $"    \u00B7    T1  {result.Modes[0].Period:F4} s")}    \u00B7    Residual  {result.ResidualN:G3} N"
            : NoResult;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(RunHint));
        RunCommand.NotifyCanExecuteChanged();
        TablesCommand.NotifyCanExecuteChanged();
        ResultsCommand.NotifyCanExecuteChanged();
        CheckCommand.NotifyCanExecuteChanged();
        MeshReportCommand.NotifyCanExecuteChanged();
        ShowLock();
    }

    private void ShowLock()
    {
        OnPropertyChanged(nameof(IsLocked));
        UnlockCommand.NotifyCanExecuteChanged();
    }
}
