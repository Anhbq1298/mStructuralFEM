using CommunityToolkit.Mvvm.ComponentModel;
using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.IO;

namespace Structural.Hosts.Desktop;

/// <summary>Chooses what the property panel shows: an edit form, a draw form, the source export or guidance.</summary>
internal sealed class PropertiesViewModel(FormContext context, OperationViewModel operation) : ObservableObject
{
    private SourceInspector? inspector;
    private string? sourceError;
    private IStructuralObject? shown;
    private object? content;
    private int mode;

    public object? Content
    {
        get => content;
        private set
        {
            (content as IDisposable)?.Dispose();
            SetProperty(ref content, value);
        }
    }

    public IReadOnlyList<string> Modes { get; } = ["ETABS source (read only)", "Native preview settings"];
    public bool HasSource => shown != null && inspector?.Contains(shown.Id) == true;

    public int ModeIndex
    {
        get => mode;
        set
        {
            if (value >= 0 && SetProperty(ref mode, value) && shown != null) Show(shown);
        }
    }

    /// <summary>Reads the source export once. A damaged export leaves the native values usable.</summary>
    public async Task LoadSource(PhysicalModel model, CancellationToken token)
    {
        if (inspector != null || model.Imported?.Input is not { } input || !input.SourceRecords.Any(r => r.Type == "UNITS")) return;
        try
        {
            inspector = await Task.Run(() => new SourceInspector(model, token), token);
        }
        catch (InvalidDataException error)
        {
            sourceError = error.Message;
        }
    }

    public string? Notice => sourceError ?? (context.Model.Imported != null ? "Imported mesh locked. Regenerate its preparation to change geometry." : null);

    public SourceObject? Source(ObjectId id) => inspector?.Find(id);

    public void Show(IStructuralObject item)
    {
        shown = item;
        OnPropertyChanged(nameof(HasSource));
        if (HasSource && mode == 0)
        {
            Content = inspector!.Describe(item.Id);
            operation.Status = "Read-only export. Source assignments may differ from the native preview.";
            return;
        }
        Content = item switch
        {
            PointObject point => new PointPropertiesViewModel(context, point),
            FrameObject frame => new FramePropertiesViewModel(context, frame),
            AreaObject { Role: AreaRole.Opening } opening => new PropertyNotes($"{opening.Label}   /   {context.Model.Definitions.NameOf(opening.Story)}", ["An opening has no section or stiffness. Edit its corners with Edit > Edit Shells."]),
            AreaObject area => new AreaPropertiesViewModel(context, area),
            _ => null
        };
        if (context.Model.Imported != null) operation.Status = sourceError ?? "Prepared mesh locked. Native preview values may differ from the export.";
    }

    /// <summary>Opens the form that draws one object from typed values.</summary>
    public void Draw(string kind)
    {
        shown = null;
        DrawFormViewModel form = kind == "Point" ? new DrawPointViewModel(context) : new DrawMemberViewModel(context, kind);
        Content = form;
        OnPropertyChanged(nameof(HasSource));
        operation.Status = form.Hint;
    }

    public void ShowGuidance(string hint)
    {
        shown = null;
        OnPropertyChanged(nameof(HasSource));
        Content = new PropertyNotes("Start drawing",
        [
            hint, "Use the level and snap controls above the plan. All levels are visible.",
            "Use the pencil tool on the left for exact coordinates or members between existing points.",
            "Press Esc to select and edit objects. Assign supports before running analysis."
        ]);
    }

    public void Clear()
    {
        shown = null;
        Content = null;
        OnPropertyChanged(nameof(HasSource));
    }
}
