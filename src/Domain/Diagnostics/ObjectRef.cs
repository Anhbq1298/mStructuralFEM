namespace Structural.Core.Diagnostics;

public readonly record struct ObjectRef(string Kind, string Label, string Story = "", ObjectId? Id = null);
