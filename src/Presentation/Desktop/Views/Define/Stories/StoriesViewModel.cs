using CommunityToolkit.Mvvm.Input;
using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

/// <summary>Edits the story table by heights. Elevations follow from the lowest story.</summary>
internal sealed class StoriesViewModel : DialogViewModelBase
{
    private readonly Option[] existing;

    public StoriesViewModel(FormContext context) : base(context)
    {
        var stories = context.Model.Definitions.Stories.OrderBy(s => s.Elevation).ToArray();
        existing = [new("None", ChoiceField.None), .. stories.Select(s => new Option(s.Id.Value, s.Id.Value))];
        Base = Add(new NumericField("Elevation of the lowest story", Dimension.Distance, context.Units, initial: stories[0].Elevation));
        Rows = [.. stories.Select((s, i) => Row(s, i == 0 ? 0 : s.Elevation - stories[i - 1].Elevation)).Reverse()];
        Original = Rows;
        AddCommand = new RelayCommand(() => Show([Row(null, Rows[0].Height.Value ?? 3), .. Rows]));
        RemoveCommand = new RelayCommand<StoryRow>(row =>
        {
            if (row == null || row == Rows[^1]) return;
            foreach (DraftField field in new DraftField[] { row.Name, row.Height, row.Master, row.Similar }) Remove(field);
            Show([.. Rows.Where(r => r != row)]);
        });
    }

    private StoryRow[] Original { get; }
    public NumericField Base { get; }
    public StoryRow[] Rows { get; private set; }
    public IRelayCommand AddCommand { get; }
    public IRelayCommand<StoryRow> RemoveCommand { get; }
    public string HeightTitle => $"Height, {Context.Units.Symbol(Dimension.Distance)}";
    public override string Help => "Height is measured to the story below. Joints keep their distance from their own story, so columns follow a changed height. " +
        "Removing a story moves the stories above it down, and a story with objects cannot be removed. " +
        "Mark one story as master and set others similar to it to repeat one edit on all of them.";
    public override string? Blocked => base.Blocked ?? (Rows.GroupBy(r => r.NewName).Any(g => g.Count() > 1) ? "Two stories have the same name."
        : Rows.Any(r => r.NewName != r.Own?.Id.Value && Rows.Any(o => o != r && o.Own?.Id.Value == r.NewName)) ? "A story cannot take the earlier name of another story in one step." : null);

    private StoryRow Row(StoryDefinition? own, double gap)
    {
        bool lowest = own != null && own.Elevation == Context.Model.Definitions.Stories.Min(s => s.Elevation);
        var height = Add(new NumericField("Height", Dimension.Distance, Context.Units, lowest ? null : NumericField.Positive, initial: gap));
        height.IsEnabled = !lowest;
        return new(own, gap, Add(new TextField("Name", own?.Id.Value ?? NextName())), height, Add(new FlagField("Master", own?.IsMaster ?? false)),
            Add(new ChoiceField("Similar to", existing, own?.SimilarTo is { } similar ? similar.Value : ChoiceField.None)));
    }

    private string NextName()
    {
        int i = Rows.Length;
        while (Rows.Any(r => r.NewName == $"Story{i}")) i++;
        return $"Story{i}";
    }

    private void Show(StoryRow[] rows)
    {
        Rows = rows;
        OnPropertyChanged(nameof(Rows));
        Update();
    }

    public override void Reset()
    {
        foreach (var field in Rows.Except(Original).SelectMany(r => new DraftField[] { r.Name, r.Height, r.Master, r.Similar })) Remove(field);
        foreach (var field in Original.Except(Rows).SelectMany(r => new DraftField[] { r.Name, r.Height, r.Master, r.Similar })) Add(field);
        Rows = Original;
        OnPropertyChanged(nameof(Rows));
        base.Reset();
    }

    protected override void UnitsRefreshed() => OnPropertyChanged(nameof(HeightTitle));

    protected override ImmutableArray<IModelCommand> Commands()
    {
        var names = Rows.Where(r => r.Own != null).ToDictionary(r => r.Own!.Id.Value, r => r.NewName);
        var stories = new List<StoryDefinition>();
        foreach (var row in Rows.Reverse())
        {
            double height = row.Height.Value!.Value;
            StoryDefinition? below = stories.Count == 0 ? null : stories[^1];
            // An untouched story keeps its stored elevation exactly.
            double elevation = below == null ? Base.Value!.Value
                : row.Own != null && row.Own.Elevation - below.Elevation == height ? row.Own.Elevation : below.Elevation + height;
            StoryId? similar = row.Similar.Name is { } name ? new(names.GetValueOrDefault(name, name)) : null;
            stories.Add(new(new(row.NewName), elevation, row.Own != null && height == row.Gap ? row.Own.Height : height, row.Master.IsChecked == true, similar));
        }
        ImmutableArray<StoryDefinition> table = [.. stories];
        var renames = Rows.Where(r => r.Own != null && r.Own.Id.Value != r.NewName)
            .Select(r => (IModelCommand)new RenameDefinition(DefinitionKind.Story, r.Own!.Id.Value, r.NewName));
        return renames.Any() || !table.SequenceEqual(Context.Model.Definitions.Stories.OrderBy(s => s.Elevation)) ? [.. renames, new DefineStories(table)] : [];
    }
}
