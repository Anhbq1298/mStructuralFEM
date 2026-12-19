namespace Structural.Core.Domain;

public sealed record CaseStiffness(StiffnessSource Source = StiffnessSource.Unstressed, string? Case = null);
