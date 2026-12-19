using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record PDeltaOptions(PDeltaMethod Method, double Tolerance, ImmutableArray<PatternCaseLoad> Loads);
