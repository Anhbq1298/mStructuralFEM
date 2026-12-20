using CommunityToolkit.Mvvm.Messaging;
using Structural.Analysis.AnalysisCases;
using Structural.Application.Files;
using Structural.Application.Interop;
using Structural.Application.Queries;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;

namespace Structural.Hosts.Desktop;

/// <summary>Creates the ViewModels of one editor and passes a new model or selection on to them. It holds no other logic.</summary>
internal sealed class EditorViewModel : IDisposable
{
    public EditorViewModel(EditorStart start, IBuildingSolver solver, IEditorWindows windows, IRecoveryCopy? recovery = null)
    {
        var files = new ModelDocuments(new ModelStore());
        Windows = windows;
        Operation = new();
        Chosen = new(Messages);
        Document = new(start, Operation, windows, files, recovery) { Refresh = Refresh };
        Context = new(start.Session, Chosen, Units, Document.Submit);
        // A run ends on a worker thread. The context reports the lock on the thread of this window.
        Context.LockChanged += Document.Announce;
        Explorer = new(Choose);
        Selection = new(Document, Operation, Context);
        Properties = new(Context, Operation);
        Drawing = new(Document, Operation);
        Drawing.Refresh();
        Drawing.ToolChanged += () =>
        {
            if (Selection.Current == null && Properties.Content is null or PropertyNotes) Properties.ShowGuidance(Drawing.Hint);
        };
        Analysis = new(Document, Operation, Context, solver, windows);
        Files = new(Document, Analysis, Operation, files, new StudyQuery(new BuildingReader(), solver), windows);
        Messages.Register<EditorViewModel, SelectionChanged>(this, static (editor, message) => editor.Select(message.Id));
    }

    private IEditorWindows Windows { get; }
    public IMessenger Messages { get; } = new WeakReferenceMessenger();
    public UnitDisplayService Units { get; } = new();
    public SelectionService Chosen { get; }
    public FormContext Context { get; }
    public OperationViewModel Operation { get; }
    public DocumentViewModel Document { get; }
    public ModelExplorerViewModel Explorer { get; }
    public SelectionViewModel Selection { get; }
    public PropertiesViewModel Properties { get; }
    public DrawingViewModel Drawing { get; }
    public AnalysisViewModel Analysis { get; }
    public FilesViewModel Files { get; }

    /// <summary>The model was replaced and every ViewModel follows it. The view redraws.</summary>
    public event Action? Refreshed;

    public Task Load() => Operation.Run(token => Refresh(null, token));

    /// <summary>Selects one object as if it was clicked. Stops drawing first.</summary>
    public void Choose(ObjectId id)
    {
        Drawing.Stop();
        Messages.Send(new SelectionChanged(id));
    }

    public void BeginDraw(string kind)
    {
        Drawing.Stop();
        Selection.Current = null;
        Properties.Draw(kind);
        Explorer.Open(ExplorerTab.Properties);
    }

    /// <summary>Shows everything known about a frame.</summary>
    public void Inspect(ObjectId id)
    {
        if (Operation.IsBusy) return;
        Choose(id);
        if (Selection.Current is not FrameObject frame) return;
        var info = new FrameInformationViewModel(Document.Model, frame, Properties.Source(id), Explorer.Find(id)!.Kind, Explorer.Lengths[id]);
        if (Windows.ShowFrame(info)) Explorer.Open(ExplorerTab.Properties);
    }

    private void Select(ObjectId id)
    {
        if (Explorer.Find(id) is not { } row) return;
        Explorer.Show(row);
        Selection.Current = row.Item;
        Properties.Show(row.Item);
        if (!Drawing.IsActive) Explorer.Open(ExplorerTab.Properties);
    }

    private async Task Refresh(ObjectId? preferred, CancellationToken token)
    {
        var model = Document.Model;
        ObjectId[] before = [.. Chosen.Ids];
        await Explorer.Refresh(model, Document.Name, token);
        await Properties.LoadSource(model, token);
        Drawing.Refresh();
        Analysis.Refresh();
        Document.Announce();
        Refreshed?.Invoke();
        var row = Explorer.Find(preferred ?? Selection.Current?.Id) ?? Explorer.Rows.FirstOrDefault();
        if (row == null)
        {
            Explorer.Show(null);
            Explorer.Open(ExplorerTab.Model);
            Selection.Current = null;
            Chosen.Set([]);
            if (Drawing.IsActive) Properties.ShowGuidance(Drawing.Hint);
            else Properties.Clear();
        }
        else
        {
            Messages.Send(new SelectionChanged(row.Item.Id));
            Selection.Restore(before);
        }
        Operation.Status = Drawing.IsActive ? Drawing.Hint
            : Properties.Notice ?? "Select an object to edit. Drag to orbit, Shift-drag to pan, wheel to zoom. Preview results.";
    }

    public void Dispose()
    {
        (Properties.Content as IDisposable)?.Dispose();
        Document.Dispose();
    }
}
