using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Core.Domain;

/// <summary>Identity and metadata shared by physical objects. Carries no behaviour.</summary>
public interface IStructuralObject
{
    ObjectId Id { get; }
    string Label { get; }
    StoryId Story { get; }
    ImmutableArray<string> Groups { get; }
    int SourceLine { get; }
    ObjectMetadata? Metadata { get; }
}
