using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public abstract record DrawArea : ModelCommand
{
    protected abstract AreaObject Area { get; }
    protected abstract AreaRole Role { get; }
    public override ObjectId Target => Area.Id;
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (Area.Role != Role)
        {
            throw new InvalidDataException($"{Name} requires the {Role} role.");
        }
        if (!Area.Corners.IsDefault && d.Areas.Any(a => a.Corners.ToHashSet().SetEquals(Area.Corners)))
        {
            throw new InvalidDataException("An area already uses those corners.");
        }
        return d with { Areas = d.Areas.Add(Area) };
    }
}
