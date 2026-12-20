using Structural.Core.Diagnostics;
using Structural.Core.Domain;
using System.Text.Json.Serialization;

namespace Structural.Analysis.Results;

public sealed record ShellResult(MemberId Owner, string Element, double F11, double F22, double F12,
    double M11, double M22, double M12, double V13, double V23)
{
    /// <summary>The physical object, or null for a model without one. Owner is its label for display.</summary>
    [JsonIgnore]
    public ObjectId? Object { get; init; }
}
