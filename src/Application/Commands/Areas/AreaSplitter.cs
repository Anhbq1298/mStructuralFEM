using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

internal static class AreaSplitter
{
    /// <summary>Replaces an area with parts that share its assignments. The first part keeps the ID and label.</summary>
    public static void Replace(GeometryEdit edit, AreaObject area, IReadOnlyList<ImmutableArray<ObjectId>> outlines)
    {
        string prefix = area.Role switch
        {
            AreaRole.Wall => "W",
            AreaRole.Floor => "F",
            _ => "O"
        };
        var parts = outlines.Select((corners, i) => i == 0 ? area with { Corners = corners } : area with
        {
            Id = edit.NextId(),
            Label = edit.NextLabel(prefix, area.Story),
            Corners = corners,
            SourceLine = 0,
            Metadata = null
        }).ToArray();
        LoadCarry.Spread(edit, area.Id, [.. parts.Select(p => p.Id)]);
        int index = edit.Model.Areas.IndexOf(area);
        edit.Model = edit.Model with { Areas = edit.Model.Areas.RemoveAt(index).InsertRange(index, parts) };
    }
}
