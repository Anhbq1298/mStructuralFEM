using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Divides a quadrilateral into a grid. Counts follow the first and second edges.</summary>
public sealed record DivideArea(ObjectId Member, int Along, int Across) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(DivideArea);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        if (area.Corners.Length != 4) throw new InvalidDataException("Choose an area with four corners.");
        if (Along is < 1 or > 200 || Across is < 1 or > 200 || Along * Across < 2)
        {
            throw new InvalidDataException("Use 1 to 200 divisions each way and at least two parts.");
        }
        var c = area.Corners.Select(id => edit.Point(id).Position).ToArray();
        ObjectId[] corners = [.. area.Corners];
        var joints = new ObjectId[Along + 1, Across + 1];
        for (int j = 0; j <= Across; j++)
        {
            for (int i = 0; i <= Along; i++)
            {
                double s = (double)i / Along;
                double t = (double)j / Across;
                var position = c[0] * ((1 - s) * (1 - t)) + c[1] * (s * (1 - t)) + c[2] * (s * t) + c[3] * ((1 - s) * t);
                // Edge joints take the diaphragm of the edge, and inner joints that of the whole area.
                ReadOnlySpan<ObjectId> near = j == 0 ? [corners[0], corners[1]] : j == Across ? [corners[3], corners[2]] :
                    i == 0 ? [corners[0], corners[3]] : i == Along ? [corners[1], corners[2]] : corners;
                joints[i, j] = edit.Joint(position, near);
            }
        }
        var outlines = new List<ImmutableArray<ObjectId>>();
        for (int j = 0; j < Across; j++)
        {
            for (int i = 0; i < Along; i++)
            {
                outlines.Add([joints[i, j], joints[i + 1, j], joints[i + 1, j + 1], joints[i, j + 1]]);
            }
        }
        AreaSplitter.Replace(edit, area, outlines);
    }
}
