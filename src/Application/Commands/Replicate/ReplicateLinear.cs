using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

public sealed record ReplicateLinear(ImmutableArray<ObjectId> Members, V3 Step, int Count, bool WithAssignments = true)
    : ReplicateCommand(Members, WithAssignments)
{
    public override string Name => nameof(ReplicateLinear);

    private protected override IReadOnlyList<CopyTransform> Copies(PhysicalModel model)
    {
        if (Count is < 1 or > 1000) throw new InvalidDataException("Make 1 to 1000 copies.");
        if (!double.IsFinite(Step.Length()) || Step.Length() <= GeometryEdit.Tolerance) throw new InvalidDataException("Use a nonzero step.");
        return [.. Enumerable.Range(1, Count).Select(n => new CopyTransform(p => p + Step * n))];
    }
}
