using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class GroupViewModel : DefinitionViewModelBase
{
    public GroupViewModel(FormContext context, string? original, string? source)
        : base(context, DefinitionKind.Group, original, source, "Group", (context.Model.Definitions.Groups.IsDefault ? context.Model.Objects().SelectMany(o => o.Groups).Distinct() : context.Model.Definitions.Groups.Select(g => g.Name)))
    {
        var own = context.Model.Definitions.Groups.IsDefault ? null : context.Model.Definitions.Groups.FirstOrDefault(g => g.Name == (original ?? source));
        Color = Add(new TextField("Display colour, #RRGGBB", own?.Color ?? "", true));
    }

    public TextField Color { get; }

    protected override IModelCommand Define() => new DefineGroup(new(NewName, ColorOf(Color)));
    public override string Help => "A named set of objects for selection and display. It has no effect on the analysis.";
}
