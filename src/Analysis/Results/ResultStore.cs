using Structural.Core.Domain;
using System.Collections.Immutable;

namespace Structural.Analysis.Results;

public sealed record ResultStore(ImmutableArray<FrameStation> Frames, ImmutableArray<ShellResult> Shells)
{
    public string Status => "Preview";
}
