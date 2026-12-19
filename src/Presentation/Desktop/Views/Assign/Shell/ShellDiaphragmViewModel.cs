using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class ShellDiaphragmViewModel : AssignmentViewModelBase<AreaObject>
{
    public ShellDiaphragmViewModel(FormContext context) : base(context, "floors")
    {
        Diaphragm = Add(new ChoiceField("Diaphragm", DefinitionOptions.Diaphragms(context.Model)));
        Refresh();
    }

    public ChoiceField Diaphragm { get; }
    public override string Help => "A rigid diaphragm ties the in-plane movement of its joints on each level. " +
        "None removes the assignment from the selected floors only.";

    protected override bool Accepts(AreaObject item) => item.Role == AreaRole.Floor;

    protected override void LoadFields()
    {
        Diaphragm.Options = DefinitionOptions.Diaphragms(Context.Model);
        Load(Diaphragm, x => x.Diaphragm ?? ChoiceField.None);
    }

    protected override IEnumerable<IModelCommand> For(AreaObject target) =>
        !Diaphragm.IsEdited || Diaphragm.Name == target.Diaphragm ? [] : [new AssignAreaDiaphragm(target.Id, Diaphragm.Name)];
}
