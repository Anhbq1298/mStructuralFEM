using System.Collections.Immutable;
using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public sealed record FloorPlan(ImmutableDictionary<ObjectId, string> Groups,
    ImmutableDictionary<ObjectId, double> LineLoads, ImmutableHashSet<ObjectId> Transferred);
