using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class ShellLoadSetViewModel : AssignmentViewModelBase<AreaObject>
{
    public ShellLoadSetViewModel(FormContext context) : base(context, "shells")
    {
        LoadSet = Add(new ChoiceField("Uniform load set", DefinitionOptions.LoadSets(context.Model)));
        Refresh();
    }

    public ChoiceField LoadSet { get; }
    public string Contents { get; private set; } = "";
    public override string Help => "Each shell refers to one set at most. A new set replaces the old one, and None removes it. Direct uniform loads stay and add to the set.";

    protected override bool Accepts(AreaObject item) => item.Role != AreaRole.Opening;

    protected override void FieldEdited() => ShowContents();

    protected override void UnitsRefreshed() => ShowContents();

    protected override void LoadFields()
    {
        LoadSet.Options = DefinitionOptions.LoadSets(Context.Model);
        var own = (Context.Model.Loads ?? new()).AreaLoadSets.ToDictionary(l => l.Target, l => l.LoadSet);
        Load(LoadSet, a => own.TryGetValue(a.Id, out var name) ? name : ChoiceField.None);
        ShowContents();
    }

    private void ShowContents()
    {
        var sets = Context.Model.Definitions.LoadSets;
        var set = sets.IsDefault ? null : sets.FirstOrDefault(s => s.Name == LoadSet.Name);
        Contents = set == null ? "" : string.Join("\n", set.Rows.Select(r =>
            $"{Context.Model.Definitions.NameOf(r.Pattern)}   {Context.Units.Format(r.Value, Dimension.Pressure)} {Context.Units.Symbol(Dimension.Pressure)}"));
        OnPropertyChanged(nameof(Contents));
    }

    protected override IEnumerable<IModelCommand> For(AreaObject target) => [];

    protected override ImmutableArray<IModelCommand> Commands() =>
        LoadSet.IsEdited ? [new AssignAreaLoadSet([.. Targets.Select(t => t.Id)], LoadSet.Name)] : [];
}
