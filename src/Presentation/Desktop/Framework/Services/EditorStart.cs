using Structural.Application.Sessions;

namespace Structural.Hosts.Desktop;

/// <summary>What an editor opens. Unsaved marks a recovered model that differs from its file.</summary>
public sealed record EditorStart(Session Session, string Name, string? Destination = null, bool Unsaved = false);
