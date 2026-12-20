using Structural.Core.Domain;

namespace Structural.Hosts.Desktop;

internal sealed record DefinitionRequest(DefinitionKind Kind, string? Key, string? Source);
