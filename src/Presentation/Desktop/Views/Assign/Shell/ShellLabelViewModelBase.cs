using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Shared by the pier and spandrel forms. A typed label wins over the list.</summary>
internal abstract class ShellLabelViewModelBase : AssignmentViewModelBase<AreaObject>
{
    private readonly Func<AreaObject, string?> own;

    protected ShellLabelViewModelBase(FormContext context, string title, Func<AreaObject, string?> own) : base(context, "walls")
    {
        this.own = own;
        Label = Add(new ChoiceField(title, Options()));
        NewLabel = Add(new TextField("Or a new label", optional: true));
        Refresh();
    }

    public ChoiceField Label { get; }
    public TextField NewLabel { get; }
    public override string Help => "Walls with the same label are read as one when forces are summed and checked. Labels add no stiffness. None removes the label.";

    private IReadOnlyList<Option> Options() => [DefinitionOptions.None, .. Context.Model.Areas.Select(own).OfType<string>().Distinct().Order(StringComparer.CurrentCulture).Select(n => new Option(n, n))];

    protected override bool Accepts(AreaObject item) => item.IsWall;

    protected override void LoadFields()
    {
        Label.Options = Options();
        Load(Label, a => own(a) ?? ChoiceField.None);
    }

    /// <summary>The label to store, or null when the draft changes nothing on this wall.</summary>
    protected (string? Name, bool Changed) Draft(AreaObject target)
    {
        string typed = NewLabel.Text.Trim();
        string? name = typed.Length > 0 ? typed : Label.IsEdited ? Label.Name : own(target);
        return (name, name != own(target));
    }
}
