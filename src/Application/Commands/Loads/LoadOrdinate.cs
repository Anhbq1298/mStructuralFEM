namespace Structural.Application.Commands;

/// <summary>A load value at a distance from end I. The command says whether the distance is in metres or a fraction of the length.</summary>
public sealed record LoadOrdinate(double Distance, double Value);
