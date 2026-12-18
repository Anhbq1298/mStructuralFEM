using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public sealed record DrawFrame(FrameObject Frame) : ModelCommand
{
    public override ObjectId Target => Frame.Id;
    public override string Name => nameof(DrawFrame);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (d.Frames.Any(f => f.I == Frame.I && f.J == Frame.J || f.I == Frame.J && f.J == Frame.I))
        {
            throw new InvalidDataException("A frame already connects those endpoints.");
        }
        return d with { Frames = d.Frames.Add(Frame) };
    }
}
