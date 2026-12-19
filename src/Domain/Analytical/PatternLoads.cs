using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>One load pattern on the analytical model: its self-weight multiplier and its nodal loads.</summary>
public sealed record PatternLoads(LoadPatternId Pattern, double SelfWeight, ImmutableArray<JointLoad> Joints);
