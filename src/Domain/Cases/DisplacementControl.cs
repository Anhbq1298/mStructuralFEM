using Structural.Core.Diagnostics;

namespace Structural.Core.Domain;

/// <summary>Stops when the joint moves by the target. m or rad.</summary>
public sealed record DisplacementControl(ObjectId Joint, AccelerationDirection Component, double Target);
