using Structural.Core.Domain;

namespace Structural.Analysis.Elements;

public readonly record struct ShellForces(double F11, double F22, double F12,
    double M11, double M22, double M12, double V13, double V23);
