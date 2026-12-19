using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Moves every object at nearby joints of the same story onto one joint.</summary>
public sealed record MergePoints(ObjectId Keep, double Tolerance) : GeometryCommand
{
    public override ObjectId Target => Keep;
    public override string Name => nameof(MergePoints);

    private protected override void Edit(GeometryEdit edit)
    {
        if (!double.IsFinite(Tolerance) || Tolerance <= 0) throw new InvalidDataException("Use a positive merge tolerance.");
        var model = edit.Model;
        var keep = Find(model.Points);
        var merged = model.Points.Where(p => p.Id != Keep && p.Story == keep.Story &&
            (p.Position - keep.Position).Length() <= Tolerance).ToArray();
        if (merged.Length == 0) throw new InvalidDataException("No joint of this story lies within the tolerance.");
        foreach (var p in merged)
        {
            if (p.Restraints != Restraint.Free && p.Restraints != keep.Restraints || p.Springs != null || p.Mass != null ||
                p.Diaphragm != null && p.Diaphragm != keep.Diaphragm)
            {
                throw new InvalidDataException($"Point {p.Label} has other assignments. Clear them before merging.");
            }
        }
        var drop = merged.Select(p => p.Id).ToHashSet();
        ObjectId Swap(ObjectId id) => drop.Contains(id) ? Keep : id;
        ImmutableArray<FrameObject> frames = [.. model.Frames.Select(f => drop.Contains(f.I) || drop.Contains(f.J) ? f with { I = Swap(f.I), J = Swap(f.J) } : f)];
        if (frames.FirstOrDefault(f => f.I == f.J) is { } collapsed)
        {
            throw new InvalidDataException($"Frame {collapsed.Label} would collapse. Delete it first.");
        }
        if (frames.GroupBy(f => f.I.Value.CompareTo(f.J.Value) < 0 ? (f.I, f.J) : (f.J, f.I))
            .FirstOrDefault(g => g.Count() > 1 && g.Any(f => f.I == Keep || f.J == Keep)) is { } pair)
        {
            throw new InvalidDataException($"Frames {string.Join(" and ", pair.Select(f => f.Label))} would overlap. Delete one first.");
        }
        LoadCarry.Retarget(edit, drop, Keep);
        edit.Model = edit.Model with
        {
            Points = model.Points.RemoveAll(p => drop.Contains(p.Id)),
            Frames = frames,
            Areas = [.. model.Areas.Select(a => a.Corners.Any(drop.Contains) ? a with { Corners = [.. a.Corners.Select(Swap)] } : a)]
        };
    }
}
