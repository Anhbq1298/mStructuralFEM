using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record MovePoint(ObjectId Point, V3 Position, Restraint? Restraints = null) : ModelCommand
{
    public override ObjectId Target => Point;
    public override string Name => nameof(MovePoint);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var point = Find(d.Points);
        var replacement = point with { Position = Position, Restraints = Restraints ?? point.Restraints };
        return d with { Points = d.Points.Replace(point, replacement) };
    }
}
