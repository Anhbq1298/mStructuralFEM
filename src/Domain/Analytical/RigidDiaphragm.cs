using System.Collections.Immutable;
namespace Structural.Core.Domain;

public sealed record RigidDiaphragm(string Name, ImmutableArray<int> Nodes);
