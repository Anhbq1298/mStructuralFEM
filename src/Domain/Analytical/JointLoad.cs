namespace Structural.Core.Domain;

/// <summary>Force and moment on one analytical node in global axes. N and N m.</summary>
public readonly record struct JointLoad(int Node, double Fx = 0, double Fy = 0, double Fz = 0,
    double Mx = 0, double My = 0, double Mz = 0);
