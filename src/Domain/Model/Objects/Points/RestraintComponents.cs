using System.Collections.Immutable;

namespace Structural.Core.Domain;

public static class RestraintComponents
{
    public static ImmutableArray<bool> Components(this Restraint value) =>
        [value.HasFlag(Restraint.U1), value.HasFlag(Restraint.U2), value.HasFlag(Restraint.U3),
         value.HasFlag(Restraint.R1), value.HasFlag(Restraint.R2), value.HasFlag(Restraint.R3)];
}
