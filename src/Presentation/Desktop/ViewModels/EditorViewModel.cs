using CommunityToolkit.Mvvm.Messaging;
using Structural.Analysis.AnalysisCases;
using Structural.Application.Files;
using Structural.Application.Queries;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using Structural.Hosts.Viewport;

namespace Structural.Hosts.Desktop;

/// <summary>Creates the ViewModels of one editor and passes a new model or selection on to them. It holds no other logic.</summary>
internal sealed class EditorViewModel : IDisposable
{
    public EditorViewModel(EditorStart start, IBuildingSolver solver, IEditorWindows windows, ModelDocuments files, StudyQuery studies, IRecoveryCopy? recovery)
    {
        Windows = windows;
        Operation = new();
        Chosen = new(Messages);
        Document = new(start, Operation, windows, files, recovery) { Refresh = Refresh };
        Context = new(start.Session, Chosen, Units, Document.Submit, Document);
        Operation.Changed += Context.Announce;
        // A run ends on a worker thread. The context reports the lock on the thread of this window.
        Context.LockChanged += Document.Announce;
        Explorer = new(Choose);
        Selection = new(Document, Operation, Context);
        Properties = new(Context, Operation);
        Drawing = new(Document, Operation);
        Context.LockChanged += Drawing.PermissionsChanged;
        Drawing.Refresh();
        Drawing.ToolChanged += ShowHint;
        Analysis = new(Document, Operation, Context, solver, windows);
        Files = new(Document, Analysis, Operation, files, studies, windows);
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
        if (!Drawing.CanDraw) return;
        Drawing.Stop();
        Selection.Current = null;
        Properties.Draw(kind);
        Explorer.Open(ExplorerTab.Properties);
    }

    /// <summary>Shows everything known about a frame.</summary>
    public void Inspect(ObjectId id)
    {
        if (!Operation.CanInspect) return;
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
        await Explorer.Refresh(model, Document.Name, token);
        await Properties.LoadSource(model, token);
        Drawing.Refresh();
        Analysis.Refresh();
        Document.Announce();
        var before = Chosen.Ids;
        var row = Explorer.Find(preferred ?? Selection.Current?.Id)
            ?? before.Select(id => Explorer.Find(id)).FirstOrDefault(item => item != null)
            ?? Explorer.Rows.FirstOrDefault();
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
            Select(row.Item.Id);
            if (preferred == row.Item.Id) Chosen.Set([row.Item.Id]);
            else Selection.Restore(before);
        }
        Refreshed?.Invoke();
        Operation.Status = Drawing.IsActive ? Drawing.Hint
            : Properties.Notice ?? "Drag right to enclose, left to cross. Ctrl adds. Shift-drag pans. Middle-drag orbits in 3D. Preview results.";
    }

    private void ShowHint()
    {
        if (Selection.Current == null && Properties.Content is null or PropertyNotes) Properties.ShowGuidance(Drawing.Hint);
    }

    private bool disposed;

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Drawing.ToolChanged -= ShowHint;
        Selection.Dispose();
        Analysis.Dispose();
        Messages.UnregisterAll(Chosen);
        (Properties.Content as IDisposable)?.Dispose();
        Operation.Changed -= Context.Announce;
        Context.Dispose();
        Messages.UnregisterAll(this);
        Document.Dispose();
    }
}
