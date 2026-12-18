namespace Structural.Core.Domain;

public sealed record StoryDefinition(StoryId Id, double Elevation, double Height, bool IsMaster = false,
    StoryId? SimilarTo = null);
