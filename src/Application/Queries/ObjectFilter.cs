using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Queries;

/// <summary>Selects objects that match every condition given.</summary>
public sealed record ObjectFilter(StoryId? Story = null, string? Group = null, string? Section = null, (V3 Min, V3 Max)? Box = null,
    bool Crossing = false)
{
    public ImmutableArray<ObjectId> Find(PhysicalModel model)
    {
        var points = model.Points.ToDictionary(p => p.Id, p => p.Position);
        bool Inside(V3 p) => Box is not { } b || p.X >= b.Min.X && p.Y >= b.Min.Y && p.Z >= b.Min.Z &&
            p.X <= b.Max.X && p.Y <= b.Max.Y && p.Z <= b.Max.Z;
        bool Fits(IStructuralObject item)
        {
            var (section, joints) = item switch
            {
                FrameObject f => (f.Section.Value, [f.I, f.J]),
                AreaObject a => (a.Section.Value, a.Corners),
                _ => (null, ImmutableArray.Create(item.Id))
            };
            return (Story == null || item.Story == Story) && (Group == null || item.Groups.Contains(Group)) &&
                (Section == null || section == Section) &&
                (Crossing ? joints.Any(id => Inside(points[id])) : joints.All(id => Inside(points[id])));
        }
        return [.. model.Points.Cast<IStructuralObject>().Concat(model.Frames).Concat(model.Areas).Where(Fits).Select(o => o.Id)];
    }
}
