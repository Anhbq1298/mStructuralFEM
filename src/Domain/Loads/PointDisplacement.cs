using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Prescribed joint movement in global axes. m and rad.</summary>
public sealed record PointDisplacement(ObjectId Id, ObjectId Target, LoadPatternId Pattern, V3 Translation, V3 Rotation = default) : IPatternLoad;
