using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class DiaphragmViewModel : DefinitionViewModelBase
{
    public DiaphragmViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.Diaphragm, original, source, "D1", DefinitionOptions.Diaphragms(context.Model).Select(o => o.Value).OfType<string>())
    {
        var own = context.Model.Definitions.Diaphragms.IsDefault ? null : context.Model.Definitions.Diaphragms.FirstOrDefault(x => x.Name == (original ?? source));
        Rigidity = Add(new ChoiceField("Rigidity", EnumOptions.Of<DiaphragmRigidity>(), own?.Rigidity ?? DiaphragmRigidity.Rigid));
    }

    public ChoiceField Rigidity { get; }

    protected override IModelCommand Define() => new DefineDiaphragm(new(NewName, Rigidity.Get<DiaphragmRigidity>()));
    public override string Help => "Rigid ties the in-plane movement of the assigned joints on each level. Semi-rigid leaves the movement to the floor stiffness. It can be stored but not analysed yet.";
}
