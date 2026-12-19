using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Pattern, Add, Replace or Delete, and a list of what the selected objects carry now.</summary>
internal abstract class LoadAssignmentViewModelBase<T> : AssignmentViewModelBase<T> where T : class, IStructuralObject
{
    protected LoadAssignmentViewModelBase(FormContext context, string plural) : base(context, plural)
    {
        var patterns = DefinitionOptions.Patterns(context.Model);
        Pattern = Add(new ChoiceField("Load pattern", patterns, patterns.FirstOrDefault()?.Value));
        Mode = Add(new ChoiceField("Action", [new("Add to existing loads", LoadEditMode.Add), new("Replace existing loads", LoadEditMode.Replace),
            new("Delete existing loads", LoadEditMode.Delete)], LoadEditMode.Replace));
    }

    public ChoiceField Pattern { get; }
    public ChoiceField Mode { get; }
    public string Current { get; private set; } = "";
    public bool Deleting => Mode.Get<LoadEditMode>() == LoadEditMode.Delete;

    /// <summary>Fields that have no meaning while deleting.</summary>
    protected abstract IEnumerable<DraftField> Magnitudes { get; }

    /// <summary>Why the magnitudes cannot be applied, or null.</summary>
    protected abstract string? MagnitudeError { get; }

    protected abstract IEnumerable<IObjectLoad> Matching(LoadAssignments loads);

    protected abstract string Describe(IObjectLoad load);

    public override string? Blocked => base.Blocked ?? (Pattern.Value == null ? "Choose a load pattern." : Deleting ? null : MagnitudeError);

    protected override string Done => Deleting ? $"Deleted from {Targets.Length} objects." : $"Applied to {Targets.Length} objects.";

    protected LoadPatternId PatternId => Pattern.Get<LoadPatternId>();

    protected override void FieldEdited()
    {
        foreach (var field in Magnitudes) field.IsEnabled = !Deleting;
        ShowCurrent();
    }

    protected override void LoadFields()
    {
        Pattern.Options = DefinitionOptions.Patterns(Context.Model);
        ShowCurrent();
    }

    protected override void UnitsRefreshed() => ShowCurrent();

    // A load draft stays after Apply, so the same load can go on other objects.
    protected override void Committed() => Refresh();

    protected override IEnumerable<IModelCommand> For(T target) => [];

    /// <summary>The first command uses the chosen action. The others add to it.</summary>
    protected static ImmutableArray<IModelCommand> Sequence<TRow>(IReadOnlyList<TRow> rows, LoadEditMode mode, Func<TRow, LoadEditMode, IModelCommand> make) =>
        [.. rows.Select((row, i) => make(row, i == 0 ? mode : LoadEditMode.Add))];

    private void ShowCurrent()
    {
        var ids = Targets.Select(t => t.Id).ToHashSet();
        var lines = Pattern.Value == null ? [] : Matching(Context.Model.Loads ?? new()).Where(l => ids.Contains(l.Target))
            .GroupBy(Describe).Select(g => $"{g.Key}   on {g.Count()}").ToArray();
        Current = lines.Length == 0 ? "None in this pattern." : string.Join("\n", lines.Take(6)) + (lines.Length > 6 ? $"\nand {lines.Length - 6} more" : "");
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(Deleting));
    }
}
