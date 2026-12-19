using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Reference to a shared uniform load set. An area holds at most one.</summary>
public sealed record AreaLoadSet(ObjectId Id, ObjectId Target, string LoadSet) : IObjectLoad;
