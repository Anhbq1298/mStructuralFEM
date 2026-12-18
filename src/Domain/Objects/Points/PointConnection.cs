using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

// LocalIndex is zero-based in native endpoint or corner order.
public readonly record struct PointConnection(ObjectId Owner, MemberFamily Family, int LocalIndex);
