namespace Structural.Core.Domain;

public sealed record MassSource(string Name, bool IncludeElements = true, bool LateralOnly = true);
