using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignAreaDiaphragm(ObjectId Member, string? Diaphragm) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignAreaDiaphragm);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var item = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(item, item with { Diaphragm = Diaphragm }) };
    }
}
