using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Structural.Analysis.AnalysisCases;
using Structural.Application.Results;
using System.IO;

namespace Structural.Hosts.Desktop;

/// <summary>Tables of one finished analysis. The numbers never change, and a note says when the model has moved on.</summary>
internal sealed class ResultTablesViewModel : ObservableObject, IDisposable
{
    private static readonly Dictionary<ResultTableKind, string> Titles = new()
    {
        [ResultTableKind.BaseReactions] = "Base Reactions",
        [ResultTableKind.JointReactions] = "Joint Reactions",
        [ResultTableKind.JointDisplacements] = "Joint Displacements",
        [ResultTableKind.StoryDrifts] = "Story Drifts",
        [ResultTableKind.FrameForces] = "Frame Forces",
        [ResultTableKind.ShellForces] = "Shell Forces",
        [ResultTableKind.Modes] = "Modal Periods and Participating Mass"
    };

    private readonly ResultTables tables;
    private readonly UnitDisplayService units;
    private readonly IEditorWindows windows;
    private readonly DocumentViewModel document;
    private readonly Structural.Core.Diagnostics.DocVersion version;
    private CancellationTokenSource? loading;
    private ResultTable? table;
    private ResultRow[] all = [];
    private Option? source;
    private Option? kind;
    private string filter = "";
    private string message = "";

    public ResultTablesViewModel(ResultTables tables, DocumentViewModel document, UnitDisplayService units, IEditorWindows windows)
    {
        this.tables = tables;
        this.document = document;
        this.units = units;
        this.windows = windows;
        version = document.Model.Version;
        Title = $"Result Tables   /   {document.Name}";
        Sources = [.. tables.Run.Sources.Select(s => new Option(s.IsCombination ? "Combination " + s.Name : s.Name, s))];
        Skipped = string.Join("\n", tables.Run.Skipped.Select(s => s.Reason));
        ExportCommand = new AsyncRelayCommand(Export, () => table != null);
        ShapeCommand = new AsyncRelayCommand(Shape, () => source != null);
        units.Changed += Render;
        document.PropertyChanged += DocumentChanged;
        source = Sources[0];
        ShowKinds();
    }

    public string Title { get; }
    public IReadOnlyList<Option> Sources { get; }
    public IReadOnlyList<Option> Kinds { get; private set; } = [];
    public string Skipped { get; }
    public IReadOnlyList<string> Headers { get; private set; } = [];
    public IReadOnlyList<ResultRow> Rows { get; private set; } = [];
    public IAsyncRelayCommand ExportCommand { get; }
    public IAsyncRelayCommand ShapeCommand { get; }
    public string Stale => document.Model.Version == version ? "" : "The model changed after this analysis. These results belong to the earlier model.";

    /// <summary>Ends when the chosen table is shown.</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    public Option? Source
    {
        get => source;
        set
        {
            if (value == null || !SetProperty(ref source, value)) return;
            ShowKinds();
        }
    }

    public Option? Kind
    {
        get => kind;
        set
        {
            // The list clears its choice when its items are replaced.
            if (value == null || !SetProperty(ref kind, value)) return;
            Loading = Load();
        }
    }

    public string Filter
    {
        get => filter;
        set
        {
            if (SetProperty(ref filter, value)) ShowRows();
        }
    }

    public string Message
    {
        get => message;
        private set => SetProperty(ref message, value);
    }

    private ResultSource Chosen => (ResultSource)source!.Value;

    private void ShowKinds()
    {
        var before = kind?.Value;
        Kinds = [.. tables.Available(Chosen).Select(k => new Option(Titles[k], k))];
        OnPropertyChanged(nameof(Kinds));
        kind = Kinds.FirstOrDefault(k => Equals(k.Value, before)) ?? Kinds.FirstOrDefault();
        OnPropertyChanged(nameof(Kind));
        Loading = Load();
    }

    private async Task Load()
    {
        loading?.Cancel();
        var current = loading = new();
        table = null;
        all = [];
        Headers = [];
        OnPropertyChanged(nameof(Headers));
        ShowRows();
        ExportCommand.NotifyCanExecuteChanged();
        if (kind == null)
        {
            Message = "This case has no results to list.";
            return;
        }
        Message = "Reading results\u2026";
        var (wanted, from) = ((ResultTableKind)kind.Value, Chosen);
        try
        {
            var made = await Task.Run(() => tables.Create(wanted, from, current.Token), current.Token);
            if (current != loading) return;
            table = made;
            Render();
        }
        catch (OperationCanceledException)
        {
            // A later choice replaced this one.
        }
        catch (Exception error) when (error is ArithmeticException or InvalidDataException or NotSupportedException)
        {
            if (current == loading) Message = error.Message;
        }
        ExportCommand.NotifyCanExecuteChanged();
    }

    private void Render()
    {
        if (table == null) return;
        Headers = [.. table.Columns.Select(c => ResultUnits.Header(c, units))];
        all = [.. table.Rows.Select(r => new ResultRow(r, table.Columns, units))];
        OnPropertyChanged(nameof(Headers));
        ShowRows();
    }

    private void ShowRows()
    {
        string text = filter.Trim();
        Rows = text == "" ? all : [.. all.Where(r => r.Contains(text))];
        OnPropertyChanged(nameof(Rows));
        if (table != null) Message = Rows.Count == all.Length ? $"{all.Length:N0} rows" : $"{Rows.Count:N0} of {all.Length:N0} rows";
    }

    /// <summary>Writes the whole table, without the filter, in the display units.</summary>
    private async Task Export()
    {
        if (table is not { } made || windows.AskSave("CSV text|*.csv", ".csv") is not { } file) return;
        try
        {
            // The columns are named before the work leaves this thread, so a unit change cannot mix units.
            var headers = made.Columns.ToDictionary(c => c, c => ResultUnits.Header(c, units));
            var fixedUnits = new UnitDisplayService { Current = units.Current };
            await Task.Run(() => File.WriteAllText(file, CsvTable.Write(made, c => headers[c], (v, c) => ResultUnits.Value(v, c, fixedUnits)), new System.Text.UTF8Encoding(true)));
            Message = "Saved " + file;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Message = error.Message;
        }
    }

    private async Task Shape()
    {
        var from = Chosen;
        try
        {
            var study = await Task.Run(() => tables.Run.Shape(from));
            windows.OpenStudy(study, $"{document.Name} \u00B7 {source!.Text}", true);
        }
        catch (NotSupportedException error)
        {
            Message = error.Message;
        }
    }

    private void DocumentChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => OnPropertyChanged(nameof(Stale));

    public void Dispose()
    {
        loading?.Cancel();
        units.Changed -= Render;
        document.PropertyChanged -= DocumentChanged;
    }
}
