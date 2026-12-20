using Structural.Application.Commands;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Hosts.Desktop;

internal sealed class PointPropertiesViewModel : PropertyFormViewModel
{
    private readonly PointObject point;
    private readonly PointFields fields;

    public PointPropertiesViewModel(FormContext context, PointObject point) : base(context, $"{point.Label}   /   {context.Model.Definitions.NameOf(point.Story)}")
    {
        this.point = point;
        fields = new(context.Units, point.Position, point.Restraints);
        foreach (var field in fields.All) Add(field);
        Groups = fields.Groups;
    }

    protected override ImmutableArray<IModelCommand> Commands() => fields.Position == point.Position && fields.Restraints == point.Restraints
        ? [] : [new MovePoint(point.Id, fields.Position, fields.Restraints)];
}
