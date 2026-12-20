using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Loads of one request: the global nodal loads, those on each frame element, and the prescribed movements by degree of freedom.</summary>
internal sealed record AppliedLoads(double[] Nodal, ILookup<int, FrameLoad> Frames, double[] Movement)
{
    public IReadOnlyList<FrameLoad> On(int element) => [.. Frames[element]];
}
