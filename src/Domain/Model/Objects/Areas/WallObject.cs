using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record WallObject(ObjectId Id, string Label, StoryId Story, ImmutableArray<ObjectId> Corners,
    ShellSectionId Section, string? Pier = null, string? Spandrel = null) : AreaObject(Id, Label, Story, Corners, Section);
