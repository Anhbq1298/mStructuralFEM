using Structural.Core.Diagnostics;
using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

/// <summary>Every load assignment of the model, one typed list per kind.</summary>
public sealed record LoadAssignments
{
    public ImmutableArray<PointForce> PointForces { get; init; } = [];
    public ImmutableArray<PointDisplacement> PointDisplacements { get; init; } = [];
    public ImmutableArray<FrameConcentratedLoad> FrameConcentrated { get; init; } = [];
    public ImmutableArray<FrameDistributedLoad> FrameDistributed { get; init; } = [];
    public ImmutableArray<AreaUniformLoad> AreaUniform { get; init; } = [];
    public ImmutableArray<AreaLoadSet> AreaLoadSets { get; init; } = [];
    public ImmutableArray<DiaphragmLoad> Diaphragm { get; init; } = [];

    [JsonIgnore]
    public bool IsEmpty => Diaphragm.IsEmpty && !ObjectLoads().Any();

    [JsonIgnore]
    public bool HasNull => PointForces.IsDefault || PointDisplacements.IsDefault || FrameConcentrated.IsDefault || FrameDistributed.IsDefault ||
        AreaUniform.IsDefault || AreaLoadSets.IsDefault || Diaphragm.IsDefault || ObjectLoads().Any(l => l == null) || Diaphragm.Any(l => l == null);

    public IEnumerable<IObjectLoad> ObjectLoads() => PointForces.Cast<IObjectLoad>().Concat(PointDisplacements).Concat(FrameConcentrated)
        .Concat(FrameDistributed).Concat(AreaUniform).Concat(AreaLoadSets);

    /// <summary>Replaces each object load with the loads the function returns.</summary>
    public LoadAssignments Rewrite(Func<IObjectLoad, IEnumerable<IObjectLoad>> change)
    {
        var all = ObjectLoads().SelectMany(change).ToArray();
        return this with
        {
            PointForces = [.. all.OfType<PointForce>()],
            PointDisplacements = [.. all.OfType<PointDisplacement>()],
            FrameConcentrated = [.. all.OfType<FrameConcentratedLoad>()],
            FrameDistributed = [.. all.OfType<FrameDistributedLoad>()],
            AreaUniform = [.. all.OfType<AreaUniformLoad>()],
            AreaLoadSets = [.. all.OfType<AreaLoadSet>()]
        };
    }
}
