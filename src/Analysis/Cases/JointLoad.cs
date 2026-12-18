using Structural.Analysis.Results;
using Structural.Core.Domain;

namespace Structural.Analysis.AnalysisCases;

public readonly record struct JointLoad(int Node, double Fx = 0, double Fy = 0, double Fz = 0,
    double Mx = 0, double My = 0, double Mz = 0);
