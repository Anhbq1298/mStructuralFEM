namespace Structural.Core.Domain;

public sealed record PatternCaseLoad(LoadPatternId Pattern, double Factor) : ICaseLoad;
