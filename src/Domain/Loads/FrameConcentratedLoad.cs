using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Force (N) or moment (N m) at a relative distance from end I.</summary>
public sealed record FrameConcentratedLoad(ObjectId Id, ObjectId Target, LoadPatternId Pattern, LoadDirection Direction, double Value,
    double Position, bool Moment = false) : IPatternLoad;
