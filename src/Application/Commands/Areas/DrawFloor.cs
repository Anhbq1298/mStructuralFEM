using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DrawFloor(FloorObject Floor) : DrawArea
{
    protected override AreaObject Area => Floor;
    public override string Name => nameof(DrawFloor);
}
