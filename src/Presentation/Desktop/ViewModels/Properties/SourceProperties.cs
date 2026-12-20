namespace Structural.Hosts.Desktop;

/// <summary>What the ETABS export says about one object. Read only.</summary>
internal sealed record SourceProperties(IReadOnlyList<SourceGroup> Groups);
