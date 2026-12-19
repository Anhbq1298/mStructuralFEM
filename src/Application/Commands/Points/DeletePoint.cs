using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DeletePoint(ObjectId Point) : ModelCommand
{
    public override ObjectId Target => Point;
    public override string Name => nameof(DeletePoint);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (d.Frames.Any(f => f.I == Target || f.J == Target) || d.Areas.Any(a => a.Corners.Contains(Target)))
        {
            throw new InvalidDataException("Remove connected frames and areas before deleting this point.");
        }
        return LoadCarry.Drop(d with { Points = d.Points.Remove(Find(d.Points)) }, Target);
    }
}
