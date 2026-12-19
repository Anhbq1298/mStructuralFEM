namespace Structural.Core.Domain;

/// <summary>The displayed name of a definition whose name differs from its key. Objects refer to the key, which never changes.</summary>
public sealed record DefinitionName(DefinitionKind Kind, string Key, string Name);
