using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record AddPoint(PointObject Point) : ModelCommand
{
    public override ObjectId Target => Point.Id;
    public override string Name => nameof(AddPoint);
    protected override PhysicalModel Change(PhysicalModel d) => d with { Points = d.Points.Add(Point) };
}
