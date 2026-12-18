using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignShellModifiers(ObjectId Member, double Membrane, double Bending) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignShellModifiers);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var area = Find(d.Areas);
        var updated = area with { MembraneScale = Membrane, BendingScale = Bending };
        return d with { Areas = d.Areas.Replace(area, updated) };
    }
}
