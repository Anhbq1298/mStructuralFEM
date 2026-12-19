using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Mirrors about the vertical plane through a plan line.</summary>
public sealed record ReplicateMirror(ImmutableArray<ObjectId> Members, V3 From, V3 To, bool WithAssignments = true)
    : ReplicateCommand(Members, WithAssignments)
{
    public override string Name => nameof(ReplicateMirror);

    private protected override IReadOnlyList<CopyTransform> Copies(PhysicalModel model)
    {
        var along = ((To - From) with { Z = 0 }).Unit();
        return [new CopyTransform(p =>
        {
            var foot = From + along * (p - From).Dot(along);
            return new(2 * foot.X - p.X, 2 * foot.Y - p.Y, p.Z);
        }, 2 * Math.Atan2(along.Y, along.X), true)];
    }
}
