using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace Structural.Core.Domain;

public sealed record MassSource(string Name, bool IncludeElements = true, bool LateralOnly = true)
{
    // Patterns whose gravity loads count as mass. Absent in older documents.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<MassLoad> Loads { get; init; }
}
