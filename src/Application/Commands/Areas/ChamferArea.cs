using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Cuts one corner at the given distances along its two edges.</summary>
public sealed record ChamferArea(ObjectId Member, int Corner, double Before, double After) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(ChamferArea);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        int n = area.Corners.Length;
        if (Corner < 0 || Corner >= n) throw new InvalidDataException("Choose an existing corner.");
        var (previous, corner, next) = (area.Corners[(Corner + n - 1) % n], area.Corners[Corner], area.Corners[(Corner + 1) % n]);
        ObjectId Cut(ObjectId toward, double distance)
        {
            var edge = edit.Point(toward).Position - edit.Point(corner).Position;
            if (!(distance > GeometryEdit.Tolerance && distance < edge.Length() - GeometryEdit.Tolerance))
            {
                throw new InvalidDataException("Each chamfer distance must be shorter than its edge.");
            }
            return edit.Joint(edit.Point(corner).Position + edge.Unit() * distance, corner, toward);
        }
        var first = Cut(previous, Before);
        var second = Cut(next, After);
        edit.Model = edit.Model with
        {
            Areas = edit.Model.Areas.Replace(area, area with
            {
                Corners = area.Corners.RemoveAt(Corner).Insert(Corner, second).Insert(Corner, first)
            })
        };
        edit.DropUnused(corner);
    }
}
