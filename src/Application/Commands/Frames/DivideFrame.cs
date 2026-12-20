using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record DivideFrame(ObjectId Member, int Parts) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(DivideFrame);

    private protected override void Edit(GeometryEdit edit)
    {
        if (Parts is < 2 or > 1000) throw new InvalidDataException("Divide into 2 to 1000 parts.");
        var frame = Find(edit.Model.Frames);
        double length = (edit.Point(frame.J).Position - edit.Point(frame.I).Position).Length();
        FrameSplitter.Split(edit, frame, Enumerable.Range(1, Parts - 1).Select(i => length * i / Parts));
    }
}
