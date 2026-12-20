using Structural.Core.Diagnostics;
using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

/// <summary>Coordinates and supports of a joint, shared by the edit form and the draw form.</summary>
internal sealed class PointFields
{
    private static readonly Restraint[] Directions = [Restraint.U1, Restraint.U2, Restraint.U3, Restraint.R1, Restraint.R2, Restraint.R3];
    private readonly NumericField[] position;
    private readonly FlagField[] locks;

    public PointFields(UnitDisplayService units, V3 at, Restraint restraints)
    {
        position = [.. new[] { ("X", at.X), ("Y", at.Y), ("Z", at.Z) }.Select(c => new NumericField(c.Item1, Dimension.Distance, units, initial: c.Item2))];
        locks = [.. Directions.Select(d => new FlagField($"Lock {d}", restraints.HasFlag(d)))];
    }

    public IEnumerable<DraftField> All => position.Concat<DraftField>(locks);
    public FieldGroup[] Groups => [new("Global coordinates", position), new("Supports", locks)];
    public V3 Position => new(position[0].Value!.Value, position[1].Value!.Value, position[2].Value!.Value);
    public Restraint Restraints => Directions.Where((_, i) => locks[i].IsChecked == true).Aggregate(Restraint.Free, (mask, d) => mask | d);
}
