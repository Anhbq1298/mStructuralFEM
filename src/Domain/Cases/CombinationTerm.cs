namespace Structural.Core.Domain;

/// <summary>A case, or another combination when Nested is set.</summary>
public sealed record CombinationTerm(string Name, double Factor, bool Nested = false);
