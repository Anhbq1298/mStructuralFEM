using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

public abstract record StructuralObject(ObjectId Id, string Label, StoryId Story)
{
    public ImmutableArray<string> Groups { get; init; } = [];
    public int SourceLine { get; init; }
}
