namespace Structural.Core.Domain;

/// <summary>
/// Four node shell element. Corners run around the element. Bending 0 makes it a membrane with three DOFs at each corner.
/// Drilling ties the rotation about the normal to the in-plane rotation of the material.
/// </summary>
public sealed record ShellQuad(string Id, int I, int J, int K, int L, Elastic Material, double Thickness, double MembraneScale = 1,
    double Bending = 0, string Section = "", bool Drilling = false) : IAnalyticalElement;
