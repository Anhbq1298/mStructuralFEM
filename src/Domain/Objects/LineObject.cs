using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

public abstract record LineObject(ObjectId Id, string Label, StoryId Story, ObjectId I, ObjectId J)
    : StructuralObject(Id, Label, Story);
