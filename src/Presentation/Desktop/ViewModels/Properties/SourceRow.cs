namespace Structural.Hosts.Desktop;

/// <summary>One value of the source export. A row without a title is a raw record.</summary>
internal sealed record SourceRow(string? Title, string Value);
