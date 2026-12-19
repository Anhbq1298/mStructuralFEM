namespace Structural.Core.Domain;

/// <summary>Pressure in the gravity direction. N/m2.</summary>
public sealed record LoadSetRow(LoadPatternId Pattern, double Value);
