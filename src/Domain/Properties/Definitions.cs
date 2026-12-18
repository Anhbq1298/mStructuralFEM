using System.Collections.Immutable;

namespace Structural.Core.Domain;

public sealed record Definitions(ImmutableArray<Material> Materials, ImmutableArray<FrameSection> FrameSections,
    ImmutableArray<ShellSection> ShellSections, ImmutableArray<StoryDefinition> Stories,
    ImmutableArray<LoadPattern> LoadPatterns, MassSource MassSource);
