using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignAreaAxes(ObjectId Member, double? Degrees) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignAreaAxes);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var item = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(item, item with { LocalAxisDegrees = Degrees }) };
    }
}
