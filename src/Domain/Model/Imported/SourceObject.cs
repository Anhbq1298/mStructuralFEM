using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record SourceObject(ObjectId Id, string Label, string Story, string? UniqueName, string? Guid,
    string? Material, SourcePoint? Point, SourceFrame? Frame, SourceArea? Area,
    ImmutableArray<SourceLoad> Loads, ImmutableArray<SourceRecord> Records,
    ImmutableArray<SourceAttribute> Assignments);
