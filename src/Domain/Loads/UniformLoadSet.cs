using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record UniformLoadSet(string Name, ImmutableArray<LoadSetRow> Rows);
