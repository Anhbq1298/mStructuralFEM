using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record CombinationDefinition(string Name, CombinationKind Kind, ImmutableArray<CombinationTerm> Terms);
