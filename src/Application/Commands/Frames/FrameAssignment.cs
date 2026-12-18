using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Application.Commands;

public abstract record FrameAssignment(ObjectId Member) : ModelCommand
{
    public override ObjectId Target => Member;
    protected abstract FrameObject Update(FrameObject frame);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        var frame = Find(d.Frames);
        return d with { Frames = d.Frames.Replace(frame, Update(frame)) };
    }
}
