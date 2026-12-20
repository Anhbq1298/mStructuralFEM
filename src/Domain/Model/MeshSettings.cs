namespace Structural.Core.Domain;

/// <summary>Automatic mesh of frames and shells. Without it every object is one element, or one fan of triangles.</summary>
public sealed record MeshSettings(double MaximumSize = 1);
