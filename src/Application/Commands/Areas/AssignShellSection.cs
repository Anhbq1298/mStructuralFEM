using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignShellSection(ObjectId Member, ShellSectionId Section) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignShellSection);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var area = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(area, area with { Section = Section }) };
    }
}
