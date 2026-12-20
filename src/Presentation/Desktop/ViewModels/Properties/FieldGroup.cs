namespace Structural.Hosts.Desktop;

/// <summary>Fields under one heading of the property panel.</summary>
internal sealed record FieldGroup(string Title, IReadOnlyList<DraftField> Fields, string? Note = null);
