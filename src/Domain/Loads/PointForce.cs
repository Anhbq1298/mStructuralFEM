using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Joint force and moment in global axes. N and N m.</summary>
public sealed record PointForce(ObjectId Id, ObjectId Target, LoadPatternId Pattern, V3 Force, V3 Moment = default) : IPatternLoad;
