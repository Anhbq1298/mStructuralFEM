using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignAreaLabels(ObjectId Member, string? Pier, string? Spandrel) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignAreaLabels);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var item = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(item, item with { Pier = Pier, Spandrel = Spandrel }) };
    }
}
