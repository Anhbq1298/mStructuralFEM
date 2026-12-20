namespace Structural.Hosts.Desktop;

/// <summary>One force component with its release and spring at both ends.</summary>
internal sealed record ReleaseRow(string Name, FlagField I, NumericField SpringI, FlagField J, NumericField SpringJ);
