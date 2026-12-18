namespace Structural.Core.Domain;

public sealed record SourceLoad(int Line, int? SetLine, string? Set, string Pattern,
    string Direction, double? NewtonsPerMetre, double? NewtonsPerSquareMetre);
