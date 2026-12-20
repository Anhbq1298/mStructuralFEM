using System.Collections.Immutable;

namespace Structural.Analysis.Meshing;

/// <summary>Size and shape summary of an automatic mesh. Angles are in degrees.</summary>
public sealed record MeshReport(int Nodes, int FrameElements, int ShellElements, int BelowTarget, double MinimumAngle,
    double MaximumAngle, double WorstAspect, ImmutableArray<string> Notes);
