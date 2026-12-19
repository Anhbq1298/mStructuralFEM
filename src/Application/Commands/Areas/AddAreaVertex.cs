using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Inserts a corner after the given one. Areas hold up to four corners until the general mesher exists.</summary>
public sealed record AddAreaVertex(ObjectId Member, int After, V3 Position) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AddAreaVertex);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        if (After < 0 || After >= area.Corners.Length) throw new InvalidDataException("Choose an existing corner.");
        var joint = edit.Joint(Position, area.Corners.AsSpan());
        edit.Model = edit.Model with
        {
            Areas = edit.Model.Areas.Replace(area, area with { Corners = area.Corners.Insert(After + 1, joint) })
        };
    }
}
