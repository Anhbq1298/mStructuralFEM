using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DrawFloor(AreaObject Floor) : DrawArea
{
    protected override AreaObject Area => Floor;
    protected override AreaRole Role => AreaRole.Floor;
    public override string Name => nameof(DrawFloor);
}
