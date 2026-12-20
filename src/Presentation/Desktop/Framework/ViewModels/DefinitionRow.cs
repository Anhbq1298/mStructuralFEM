namespace Structural.Hosts.Desktop;

/// <summary>One line of a definition list. The key finds the definition and the name shows it.</summary>
internal sealed record DefinitionRow(string Key, string Name, string Detail);
