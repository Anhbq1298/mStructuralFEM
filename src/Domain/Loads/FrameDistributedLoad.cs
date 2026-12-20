using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Force (N/m) or moment (N m/m) that varies linearly between two relative distances from end I.</summary>
public sealed record FrameDistributedLoad(ObjectId Id, ObjectId Target, LoadPatternId Pattern, LoadDirection Direction, double Start, double End,
    double From = 0, double To = 1, bool Moment = false) : IPatternLoad;
