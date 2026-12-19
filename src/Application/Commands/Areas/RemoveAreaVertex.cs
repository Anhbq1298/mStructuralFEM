using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record RemoveAreaVertex(ObjectId Member, int Corner) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(RemoveAreaVertex);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        if (Corner < 0 || Corner >= area.Corners.Length || area.Corners.Length < 4)
        {
            throw new InvalidDataException("Choose an existing corner of an area with at least four.");
        }
        var joint = area.Corners[Corner];
        edit.Model = edit.Model with
        {
            Areas = edit.Model.Areas.Replace(area, area with { Corners = area.Corners.RemoveAt(Corner) })
        };
        edit.DropUnused(joint);
    }
}
