using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Copies objects from their top story to others. Heights follow the target stories.</summary>
public sealed record ReplicateToStories(ImmutableArray<ObjectId> Members, ImmutableArray<StoryId> Stories, bool WithAssignments = true)
    : ReplicateCommand(Members, WithAssignments)
{
    public override string Name => nameof(ReplicateToStories);

    private protected override IReadOnlyList<CopyTransform> Copies(PhysicalModel model)
    {
        if (Stories.IsDefaultOrEmpty || Stories.Distinct().Count() != Stories.Length) throw new InvalidDataException("Choose distinct stories.");
        var levels = model.Definitions.Stories.OrderBy(s => s.Elevation).ToArray();
        int Index(StoryId id) => Array.FindIndex(levels, s => s.Id == id) is >= 0 and var i ? i : throw new InvalidDataException($"Unknown story {id.Value}.");
        int source = model.Objects().Where(o => Members.Contains(o.Id)).Select(o => Index(o.Story)).DefaultIfEmpty(0).Max();
        return [.. Stories.Where(s => Index(s) != source).Select(target =>
        {
            int shift = Index(target) - source;
            return new CopyTransform(p =>
            {
                int at = Array.FindIndex(levels, s => s.Elevation >= p.Z - GeometryEdit.Tolerance);
                if (at < 0 || at + shift < 0 || at + shift >= levels.Length)
                {
                    throw new InvalidDataException($"The copy to {target.Value} would leave the story range.");
                }
                return p with { Z = levels[at + shift].Elevation + (p.Z - levels[at].Elevation) };
            });
        })];
    }
}
