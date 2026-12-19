using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DrawWall(AreaObject Wall) : DrawArea
{
    protected override AreaObject Area => Wall;
    protected override AreaRole Role => AreaRole.Wall;
    public override string Name => nameof(DrawWall);
}
