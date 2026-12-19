using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record SpectrumFunction(string Name, ImmutableArray<SpectrumPoint> Points);
