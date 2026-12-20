namespace Structural.Hosts.Desktop;

/// <summary>Plain text in the property panel, for guidance or for an object without fields.</summary>
internal sealed record PropertyNotes(string Title, IReadOnlyList<string> Lines);
