using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>The manual lateral load of one diaphragm, story and pattern, for example wind or seismic forces from another calculation.</summary>
internal sealed class DiaphragmLoadViewModel : DialogViewModelBase
{
    public DiaphragmLoadViewModel(FormContext context) : base(context)
    {
        var patterns = DefinitionOptions.Patterns(context.Model);
        Pattern = Add(new ChoiceField("Load pattern", patterns, patterns.FirstOrDefault()?.Value));
        Mode = Add(new ChoiceField("Action", [new("Add to existing loads", LoadEditMode.Add), new("Replace existing loads", LoadEditMode.Replace),
            new("Delete existing loads", LoadEditMode.Delete)], LoadEditMode.Replace));
        IReadOnlyList<Option> diaphragms = [.. DefinitionOptions.Diaphragms(context.Model).Where(o => o != DefinitionOptions.None)];
        Diaphragm = Add(new ChoiceField("Diaphragm", diaphragms, diaphragms.FirstOrDefault()?.Value));
        var stories = Stories();
        Story = Add(new ChoiceField("Story", stories, stories.FirstOrDefault()?.Value));
        ForceX = Add(new NumericField("Force X", Dimension.Load, context.Units, initial: 0));
        ForceY = Add(new NumericField("Force Y", Dimension.Load, context.Units, initial: 0));
        Moment = Add(new NumericField("Moment about Z", Dimension.Moment, context.Units, initial: 0));
        Point = Add(new ChoiceField("Acts at", [new("Centre of mass", DiaphragmLoadPoint.CentreOfMass), new("Geometric centre", DiaphragmLoadPoint.GeometricCentre),
            new("Given point", DiaphragmLoadPoint.User)], DiaphragmLoadPoint.CentreOfMass));
        X = Add(new NumericField("Point X", Dimension.Distance, context.Units, initial: 0));
        Y = Add(new NumericField("Point Y", Dimension.Distance, context.Units, initial: 0));
        FieldEdited();
    }

    public ChoiceField Pattern { get; }
    public ChoiceField Mode { get; }
    public ChoiceField Diaphragm { get; }
    public ChoiceField Story { get; }
    public NumericField ForceX { get; }
    public NumericField ForceY { get; }
    public NumericField Moment { get; }
    public ChoiceField Point { get; }
    public NumericField X { get; }
    public NumericField Y { get; }

    /// <summary>What the chosen diaphragm, story and pattern carry now.</summary>
    public string Current { get; private set; } = "";
    private bool Deleting => Mode.Get<LoadEditMode>() == LoadEditMode.Delete;

    public override string Help => "Global axes. The moment follows the right-hand rule. Enter characteristic forces worked out elsewhere, such as wind or seismic story forces. " +
        "Replace and Delete act only on this diaphragm, story and pattern.";

    public override string? Blocked => base.Blocked ?? (Pattern.Value == null ? "Choose a load pattern." : Diaphragm.Value == null ? "Define a diaphragm first."
        : Story.Value == null ? "Assign this diaphragm to joints or shells of a story first." : !Deleting && ForceX.Value is null or 0 && ForceY.Value is null or 0 && Moment.Value is null or 0 ? "Enter a force or moment." : null);

    protected override string Done => Deleting ? "Deleted." : "Applied.";

    /// <summary>Stories that have joints or shells of the chosen diaphragm, from the top.</summary>
    private IReadOnlyList<Option> Stories()
    {
        var model = Context.Model;
        if (Diaphragm.Name == null) return [];
        var used = model.Points.Where(p => p.Diaphragm == Diaphragm.Name).Select(p => p.Story).Concat(model.Areas.Where(a => a.Diaphragm == Diaphragm.Name).Select(a => a.Story)).ToHashSet();
        return [.. model.Definitions.Stories.Where(s => used.Contains(s.Id)).OrderByDescending(s => s.Elevation).Select(s => new Option(model.Definitions.NameOf(s.Id), s.Id))];
    }

    protected override void FieldEdited()
    {
        Story.Options = Stories();
        foreach (var field in new DraftField[] { ForceX, ForceY, Moment, Point }) field.IsEnabled = !Deleting;
        X.IsEnabled = Y.IsEnabled = !Deleting && Point.Get<DiaphragmLoadPoint>() == DiaphragmLoadPoint.User;
        ShowCurrent();
    }

    // The draft stays after Apply, so the next story needs only its own change.
    protected override void Committed() => ShowCurrent();

    protected override void UnitsRefreshed() => ShowCurrent();

    protected override ImmutableArray<IModelCommand> Commands()
    {
        bool user = X.IsEnabled;
        return [new AssignDiaphragmLoad(Diaphragm.Name!, Story.Get<StoryId>(), Pattern.Get<LoadPatternId>(), Mode.Get<LoadEditMode>(), ForceX.Value ?? 0, ForceY.Value ?? 0,
            Moment.Value ?? 0, Point.Get<DiaphragmLoadPoint>(), user ? X.Value ?? 0 : 0, user ? Y.Value ?? 0 : 0)];
    }

    private void ShowCurrent()
    {
        string F(double v, Dimension d) => Context.Units.Format(v, d);
        var lines = (Context.Model.Loads?.Diaphragm ?? []).Where(l => l.Diaphragm == Diaphragm.Name && Equals(l.Story, Story.Value) && Equals(l.Pattern, Pattern.Value))
            .Select(l => $"FX {F(l.FX, Dimension.Load)}, FY {F(l.FY, Dimension.Load)} {Context.Units.Symbol(Dimension.Load)}, MZ {F(l.MZ, Dimension.Moment)} {Context.Units.Symbol(Dimension.Moment)}").ToArray();
        Current = lines.Length == 0 ? "None." : string.Join("\n", lines);
        OnPropertyChanged(nameof(Current));
    }
}
