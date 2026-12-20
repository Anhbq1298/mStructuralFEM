using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AssignFrameMassWeight(ObjectId Member, double? Mass, double? Weight) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignFrameMassWeight);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var item = Find(d.Frames);
        return d with { Frames = d.Frames.Replace(item, item with { MassModifier = Mass, WeightModifier = Weight }) };
    }
}
