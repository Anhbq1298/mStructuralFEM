using Structural.Analysis.Results;
using Structural.Core.Numerics;
using System.Collections.Immutable;

namespace Structural.Analysis.AnalysisCases;

internal static class ModalProcedure
{
    /// <param name="force">Nodal forces that hold a displacement, with every stiffness term the factor has.</param>
    public static ImmutableArray<Mode> Solve(StructuralSystem system, ILinearFactor factor, int count, Func<double[], double[]> force, CancellationToken token)
    {
        if (count == 0) return [];
        var dofs = system.Dofs;
        var (diagonal, influence) = dofs.Mass(system.Building, system.Inertia, Centre(system, 0), Centre(system, 1));
        double Dot(double[] a, double[] b) => a.Select((v, i) => v * b[i] * diagonal[i]).Sum();
        Mode Recover(Eigenpair e)
        {
            var shape = dofs.Expand(e.Vector);
            var projected = dofs.Project(force(shape));
            double diff = 0, reference = 0;
            foreach (int r in dofs.NodeOrder())
            {
                double expected = e.Lambda * diagonal[r] * e.Vector[r];
                diff += Math.Pow(projected[r] - expected, 2);
                reference += expected * expected;
            }
            double error = Math.Sqrt(diff / reference);
            if (!(error < 1e-7 && Math.Abs(Dot(e.Vector, e.Vector) - 1) < 1e-8)) throw new ArithmeticException($"Modal residual or normalization failed {error}.");
            var participation = influence.Select(v => Dot(v, v) > 0 ? 100 * Math.Pow(Dot(v, e.Vector), 2) / Dot(v, v) : 0).ToImmutableArray();
            return new(2 * Math.PI / Math.Sqrt(e.Lambda), participation, error, [.. shape]);
        }
        return [.. Eigen.Lowest(factor, diagonal, count, token).Select(Recover)];
    }

    // Centre of the mass that can move in the other direction.
    private static double Centre(StructuralSystem system, int axis)
    {
        double sum = 0, total = 0;
        for (int i = 0; i < system.Mass.Length; i++)
        {
            if (!system.Dofs.IsActive(6 * i + 1 - axis)) continue;
            double mass = system.Inertia[6 * i + 1 - axis];
            sum += mass * system.Position(i)[axis];
            total += mass;
        }
        return total == 0 ? 0 : sum / total;
    }
}
