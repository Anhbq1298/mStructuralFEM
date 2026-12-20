namespace Structural.Core.Domain;

/// <summary>Step controls have no defaults here because those of ETABS are not confirmed. No control means full load.</summary>
public sealed record NonlinearStaticOptions(GeometricNonlinearity Geometry, int MaximumSteps, int MaximumNullSteps,
    int MaximumConstantStiffnessIterations, int MaximumNewtonIterations, double Tolerance, string? ContinueFrom = null,
    DisplacementControl? Control = null, int SavedSteps = 1) : ICaseOptions;
