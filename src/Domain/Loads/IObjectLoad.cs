using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>One assignment on one physical object. The ID stays stable across edits.</summary>
public interface IObjectLoad
{
    ObjectId Id { get; init; }
    ObjectId Target { get; init; }
}
