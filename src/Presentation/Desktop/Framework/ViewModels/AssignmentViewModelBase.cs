using Structural.Core.Diagnostics;
using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>A modeless form that edits the selected objects of one kind.</summary>
internal abstract class AssignmentViewModelBase<T> : DialogViewModelBase where T : class, IStructuralObject
{
    private readonly SynchronizationContext? ui = SynchronizationContext.Current;
    private readonly string plural;
    private ImmutableArray<ObjectId> loaded = [];

    protected AssignmentViewModelBase(FormContext context, string plural) : base(context)
    {
        this.plural = plural;
        Context.Selection.Changed += SelectionChanged;
        Context.Session.ModelChanged += ModelChanged;
    }

    public ImmutableArray<T> Targets { get; private set; } = [];
    public string Summary { get; private set; } = "";
    public override string? Blocked => Targets.IsEmpty ? $"Select {plural} in the view first." : base.Blocked;
    protected override string Done => $"Assigned to {Targets.Length} {plural}.";

    protected virtual bool Accepts(T item) => true;

    /// <summary>Shows the stored values of the targets with the Load helper.</summary>
    protected abstract void LoadFields();

    protected bool Conflict { get; private set; }
    private bool same;

    protected void Load(DraftField field, Func<T, object?> value) => Conflict |= field.Load(Targets.Select(value), same);

    protected abstract IEnumerable<IModelCommand> For(T target);

    protected override ImmutableArray<IModelCommand> Commands() => [.. Targets.SelectMany(For)];

    protected override void Committed()
    {
        foreach (var field in Fields) field.Reset();
        Refresh();
    }

    /// <summary>Call once at the end of the derived constructor.</summary>
    protected void Refresh()
    {
        var chosen = Context.Selection.Ids.ToHashSet();
        Targets = [.. Objects(Context.Model).Where(o => chosen.Contains(o.Id) && Accepts(o))];
        ImmutableArray<ObjectId> ids = [.. Targets.Select(t => t.Id)];
        same = ids.SequenceEqual(loaded);
        loaded = ids;
        Conflict = false;
        LoadFields();
        if (Conflict) Say("The same value was changed elsewhere. The form shows the new value.", true);
        int other = chosen.Count - Targets.Length;
        Summary = chosen.Count == 0 ? "Nothing selected" : $"{Targets.Length} {plural} selected" + (other > 0 ? $", {other} other objects not used here" : "");
        OnPropertyChanged(nameof(Targets));
        OnPropertyChanged(nameof(Summary));
        Update();
    }

    private static IEnumerable<T> Objects(PhysicalModel model) =>
        model.Points.OfType<T>().Concat(model.Frames.OfType<T>()).Concat(model.Areas.OfType<T>());

    private void SelectionChanged()
    {
        if (Busy) return;
        Say("");
        Refresh();
    }

    // The session can report from a worker thread.
    private void ModelChanged(PhysicalModel model)
    {
        void Show()
        {
            // A commit from this form refreshes when it finishes.
            if (!Busy) Refresh();
        }
        if (ui == null || ui == SynchronizationContext.Current) Show();
        else ui.Post(_ => Show(), null);
    }

    public override void Dispose()
    {
        Context.Selection.Changed -= SelectionChanged;
        Context.Session.ModelChanged -= ModelChanged;
        base.Dispose();
    }
}
