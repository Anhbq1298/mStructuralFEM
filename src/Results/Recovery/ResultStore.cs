using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.Results;

public sealed record FrameStation(MemberId Owner, string Element, double Station,
    double P, double V2, double V3, double T, double M2, double M3);

public sealed record ShellResult(MemberId Owner, string Element, double F11, double F22, double F12,
    double M11, double M22, double M12, double V13, double V23);

public sealed record ResultStore(ImmutableArray<FrameStation> Frames, ImmutableArray<ShellResult> Shells)
{
    public string Status => "Preview";
}
