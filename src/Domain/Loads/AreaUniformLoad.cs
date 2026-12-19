using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Pressure on the true area. N/m2.</summary>
public sealed record AreaUniformLoad(ObjectId Id, ObjectId Target, LoadPatternId Pattern, LoadDirection Direction, double Value) : IPatternLoad;
