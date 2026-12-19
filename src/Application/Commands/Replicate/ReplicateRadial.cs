using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Application.Commands;

/// <summary>Turns copies about a vertical axis, counter-clockwise in degrees, with an optional rise per copy.</summary>
public sealed record ReplicateRadial(ImmutableArray<ObjectId> Members, V3 Centre, double StepDegrees, int Count, double Rise = 0,
    bool WithAssignments = true) : ReplicateCommand(Members, WithAssignments)
{
    public override string Name => nameof(ReplicateRadial);

    private protected override IReadOnlyList<CopyTransform> Copies(PhysicalModel model)
    {
        if (Count is < 1 or > 1000) throw new InvalidDataException("Make 1 to 1000 copies.");
        if (!double.IsFinite(StepDegrees) || !double.IsFinite(Rise) || StepDegrees == 0) throw new InvalidDataException("Use a nonzero angle.");
        return [.. Enumerable.Range(1, Count).Select(n =>
        {
            double turn = StepDegrees * n * Math.PI / 180;
            var (sin, cos) = StepDegrees * n % 90 == 0 ? (Math.Round(Math.Sin(turn)), Math.Round(Math.Cos(turn))) : Math.SinCos(turn);
            return new CopyTransform(p =>
            {
                var (x, y) = (p.X - Centre.X, p.Y - Centre.Y);
                return new(Centre.X + x * cos - y * sin, Centre.Y + x * sin + y * cos, p.Z + Rise * n);
            }, turn);
        })];
    }
}
