using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DrawOpening(AreaObject Opening) : DrawArea
{
    protected override AreaObject Area => Opening;
    protected override AreaRole Role => AreaRole.Opening;
    public override string Name => nameof(DrawOpening);
}
