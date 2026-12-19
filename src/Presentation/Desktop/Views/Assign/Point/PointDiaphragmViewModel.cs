using Structural.Application.Commands;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed class PointDiaphragmViewModel : AssignmentViewModelBase<PointObject>
{
    public PointDiaphragmViewModel(FormContext context) : base(context, "joints")
    {
        Diaphragm = Add(new ChoiceField("Diaphragm", DefinitionOptions.Diaphragms(context.Model)));
        Refresh();
    }

    public ChoiceField Diaphragm { get; }
    public override string Help => "A rigid diaphragm ties the in-plane movement of its joints on each level. " +
        "None removes the assignment from the selected joints only.";

    protected override void LoadFields()
    {
        Diaphragm.Options = DefinitionOptions.Diaphragms(Context.Model);
        Load(Diaphragm, x => x.Diaphragm ?? ChoiceField.None);
    }

    protected override IEnumerable<IModelCommand> For(PointObject target) =>
        !Diaphragm.IsEdited || Diaphragm.Name == target.Diaphragm ? [] : [new AssignPointDiaphragm(target.Id, Diaphragm.Name)];
}
