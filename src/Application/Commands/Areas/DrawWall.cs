using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DrawWall(WallObject Wall) : DrawArea
{
    protected override AreaObject Area => Wall;
    public override string Name => nameof(DrawWall);
}
