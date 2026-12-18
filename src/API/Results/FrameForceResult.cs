using Structural.Analysis.Results;
using Structural.Core.Diagnostics;
using System.Collections.Immutable;

namespace Structural.Application.StructuralAPI;

public sealed record FrameForceResult(DocVersion Revision, string CaseName, ObjectId Frame,
    ImmutableArray<FrameStation> Stations)
{
    public string Units => "m, N, N m";
    public string Axes => "Physical frame local";
    public string Status => "Preview";
}
