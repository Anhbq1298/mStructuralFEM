using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignPointSprings(ObjectId Member, PointSprings? Springs) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignPointSprings);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var item = Find(d.Points);
        return d with { Points = d.Points.Replace(item, item with { Springs = Springs }) };
    }
}
