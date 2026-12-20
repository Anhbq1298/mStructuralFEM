using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DeleteMember(ObjectId Member) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(DeleteMember);
    protected override PhysicalModel Change(PhysicalModel d) => LoadCarry.Drop(d.Frames.Any(f => f.Id == Target)
        ? d with { Frames = d.Frames.Remove(Find(d.Frames)) }
        : d with { Areas = d.Areas.Remove(Find(d.Areas)) }, Target);
}
