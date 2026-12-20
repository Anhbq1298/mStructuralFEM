using Structural.Analysis.Elements;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

/// <summary>Finds the stiffness of a structure that holds given loads. The axial forces and the stiffness are updated until they agree.</summary>
internal static class PreloadProcedure
{
    private const int MaximumIterations = 30;

    public static (StructuralSystem System, ILinearFactor Factor) Solve(StructuralSystem elastic, ILinearFactor factor, Preload preload, CancellationToken token)
    {
        double[] weights = [.. elastic.Weights.Select(w => w * preload.Loads.Gravity)];
        var applied = LoadAssembler.Build(elastic, weights, preload.Loads, token);
        var system = elastic;
        var held = new InitialForce[elastic.Parts.Count];
        double change = 0;
        for (int iteration = 0; iteration < MaximumIterations; iteration++)
        {
            token.ThrowIfCancellationRequested();
            var current = system;
            double[] Force(double[] u)
            {
                var force = current.Force(u);
                current.AddCorrection(u, force);
                return force;
            }
            var moved = StaticProcedure.Solve(system, factor, applied.Nodal, applied.Movement, Force).Displacement;
            InitialForce[] next = [.. system.Parts.Select((p, i) => p.Element is IGeometricElement element ? element.InitialForce(p.Stiffness, moved, applied.On(i)) : default)];
            change = Change(elastic, held, next);
            if (change <= preload.Tolerance) return (system, factor);
            held = next;
            system = elastic.Under(held, token);
            try
            {
                factor = system.Factorize(token);
            }
            catch (ArithmeticException error)
            {
                throw new ArithmeticException($"MS1603 The structure is not stable under the P-Delta loads {preload.Description}. {error.Message}", error);
            }
        }
        throw new ArithmeticException($"MS1603 P-Delta under {preload.Description} did not converge in {MaximumIterations} iterations. The last change of force was {change:G3}.");
    }

    /// <summary>Relative change of the forces. Frames hold N and shells N/m, so each kind is compared with itself.</summary>
    private static double Change(StructuralSystem system, InitialForce[] before, InitialForce[] after)
    {
        double worst = 0;
        foreach (var kind in Enumerable.Range(0, after.Length).GroupBy(i => system.Parts[i].Element is IShellResultElement))
        {
            double size = kind.Sum(i => Square(after[i]));
            if (size > 0) worst = Math.Max(worst, Math.Sqrt(kind.Sum(i => Square(new(after[i].F11 - before[i].F11, after[i].F22 - before[i].F22, after[i].F12 - before[i].F12))) / size));
        }
        return worst;
    }

    private static double Square(InitialForce f) => f.F11 * f.F11 + f.F22 * f.F22 + 2 * f.F12 * f.F12;
}
