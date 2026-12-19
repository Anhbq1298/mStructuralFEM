using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Cuts an area with the line through two positions in its plane.</summary>
public sealed record SplitArea(ObjectId Member, V3 From, V3 To) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(SplitArea);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        var corners = area.Corners.Select(edit.Point).ToArray();
        var normal = (corners[1].Position - corners[0].Position).Cross(corners[2].Position - corners[0].Position).Unit();
        if (Math.Abs((From - corners[0].Position).Dot(normal)) > 1e-6 || Math.Abs((To - corners[0].Position).Dot(normal)) > 1e-6)
        {
            throw new InvalidDataException("The cutting line must lie in the plane of the area.");
        }
        var across = normal.Cross((To - From).Unit());
        var left = ImmutableArray.CreateBuilder<ObjectId>();
        var right = ImmutableArray.CreateBuilder<ObjectId>();
        for (int i = 0; i < corners.Length; i++)
        {
            var (a, b) = (corners[i], corners[(i + 1) % corners.Length]);
            double da = (a.Position - From).Dot(across);
            double db = (b.Position - From).Dot(across);
            if (da >= -GeometryEdit.Tolerance) left.Add(a.Id);
            if (da <= GeometryEdit.Tolerance) right.Add(a.Id);
            if (da > GeometryEdit.Tolerance && db < -GeometryEdit.Tolerance || da < -GeometryEdit.Tolerance && db > GeometryEdit.Tolerance)
            {
                var cut = edit.Joint(a.Position + (b.Position - a.Position) * (da / (da - db)), a.Id, b.Id);
                left.Add(cut);
                right.Add(cut);
            }
        }
        if (left.Count < 3 || right.Count < 3) throw new InvalidDataException("The line does not cut this area in two.");
        AreaSplitter.Replace(edit, area, [left.ToImmutable(), right.ToImmutable()]);
    }
}
