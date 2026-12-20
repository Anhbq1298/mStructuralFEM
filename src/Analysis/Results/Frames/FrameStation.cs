using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Text.Json.Serialization;

namespace Structural.Analysis.Results;

public sealed record FrameStation(MemberId Owner, string Element, double Station,
    double P, double V2, double V3, double T, double M2, double M3)
{
    /// <summary>The physical object, or null for a model without one. Owner is its label for display.</summary>
    [JsonIgnore]
    public ObjectId? Object { get; init; }
}
