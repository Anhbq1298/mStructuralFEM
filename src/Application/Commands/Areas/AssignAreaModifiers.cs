using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignAreaModifiers(ObjectId Member, ShellModifiers Modifiers) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignAreaModifiers);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var item = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(item, item with { Modifiers = Modifiers }) };
    }
}
