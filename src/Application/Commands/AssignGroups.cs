using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record AssignGroups(ObjectId Member, ImmutableArray<string> Groups) : ModelCommand
{
    public override ObjectId Target => Member;
    public override string Name => nameof(AssignGroups);
    protected override PhysicalModel Change(PhysicalModel d)
    {
        if (Groups.IsDefault || Groups.Distinct(StringComparer.Ordinal).Count() != Groups.Length)
        {
            throw new InvalidDataException("Supply distinct group names.");
        }
        if (d.Points.FirstOrDefault(x => x.Id == Target) is { } point)
        {
            return d with { Points = d.Points.Replace(point, point with { Groups = Groups }) };
        }
        if (d.Frames.FirstOrDefault(x => x.Id == Target) is { } frame)
        {
            return d with { Frames = d.Frames.Replace(frame, frame with { Groups = Groups }) };
        }
        var area = Find(d.Areas);
        return d with { Areas = d.Areas.Replace(area, area with { Groups = Groups }) };
    }
}
