namespace Structural.Core.Domain;

/// <summary>Optional provenance. Never used as an identifier.</summary>
public sealed record ObjectMetadata(string? UniqueName = null, string? SourceApplication = null, string? SourceId = null,
    string? Notes = null);
