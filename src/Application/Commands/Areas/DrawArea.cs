using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public abstract record DrawArea : ModelCommand
{
    protected abstract AreaObject Area { get; }
    public override ObjectId Target => Area.Id;
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (!Area.Corners.IsDefault && d.Areas.Any(a => a.Corners.ToHashSet().SetEquals(Area.Corners)))
        {
            throw new InvalidDataException("An area already uses those corners.");
        }
        return d with { Areas = d.Areas.Add(Area) };
    }
}
