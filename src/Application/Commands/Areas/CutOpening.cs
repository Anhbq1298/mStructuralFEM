using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Adds a rectangular opening inside a floor or wall. Distances start at the first corner of the area. Along follows its first edge. m.</summary>
public sealed record CutOpening(ObjectId Member, double Along, double Across, double Length, double Width) : GeometryCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(CutOpening);

    private protected override void Edit(GeometryEdit edit)
    {
        var area = Find(edit.Model.Areas);
        if (area.Role == AreaRole.Opening) throw new InvalidDataException("Choose a floor or wall.");
        if (!(Length > GeometryEdit.Tolerance && Width > GeometryEdit.Tolerance) || !double.IsFinite(Along + Across + Length + Width))
        {
            throw new InvalidDataException("The opening needs a positive length and width.");
        }
        V3[] outline = [.. area.Corners.Select(id => edit.Point(id).Position)];
        var x = (outline[1] - outline[0]).Unit();
        var y = AreaOutline.Normal(outline).Unit().Cross(x);
        V3 At(double a, double b) => outline[0] + x * a + y * b;
        V3[] hole = [At(Along, Across), At(Along + Length, Across), At(Along + Length, Across + Width), At(Along, Across + Width)];
        if (!AreaOutline.Contains(outline, hole)) throw new InvalidDataException("The opening must lie inside the area.");
        foreach (var other in edit.Model.Areas.Where(a => a.Role == AreaRole.Opening))
        {
            if (AreaOutline.Overlap([.. other.Corners.Select(id => edit.Point(id).Position)], hole))
            {
                throw new InvalidDataException($"The opening overlaps {other.Label}.");
            }
        }
        ImmutableArray<ObjectId> corners = [.. hole.Select(p => edit.Joint(p))];
        edit.Model = edit.Model with
        {
            Areas = edit.Model.Areas.Add(new(edit.NextId(), edit.NextLabel("O", area.Story), area.Story, corners, default, AreaRole.Opening))
        };
    }
}
