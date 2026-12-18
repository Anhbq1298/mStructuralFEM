using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Two-point link input. Active links require a formulation before analysis.</summary>
public sealed record LinkObject(ObjectId Id, string Label, StoryId Story, ObjectId I, ObjectId J,
    string Property) : LineObject(Id, Label, Story, I, J);
