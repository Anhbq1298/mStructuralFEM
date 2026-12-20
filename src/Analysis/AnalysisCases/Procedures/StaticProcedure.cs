using Structural.Analysis.Elements;
using Structural.Core.Domain;
using Structural.Core.Numerics;

namespace Structural.Analysis.AnalysisCases;

internal static class StaticProcedure
{
    /// <param name="movement">Prescribed displacement of each restrained degree of freedom.</param>
    /// <param name="force">Nodal forces that hold a displacement, with every stiffness term the factor has.</param>
    public static StaticSolution Solve(StructuralSystem system, ILinearFactor factor, double[] applied, double[] movement, Func<double[], double[]> force)
    {
        var nodes = system.Building.Nodes;
        bool moves = movement.Any(m => m != 0);
        double scale = applied.Sum(Math.Abs);
        var driving = applied;
        if (moves)
        {
            var held = force(movement);
            scale += held.Sum(Math.Abs);
            driving = [.. applied.Select((f, i) => f - held[i])];
        }
        var displacement = system.Dofs.Expand(factor.Solve(system.Dofs.Project(driving)));
        if (moves) displacement = [.. displacement.Select((u, i) => u + movement[i])];
        var reactions = force(displacement);
        for (int i = 0; i < applied.Length; i++)
        {
            if (applied[i] != 0) reactions[i] -= applied[i];
        }
        double residual = system.Dofs.Project(reactions).Select(Math.Abs).DefaultIfEmpty().Max();
        var total = new double[6];
        for (int i = 0; i < reactions.Length; i++)
        {
            int d = i % 6;
            if (system.Dofs.IsActive(i) || (nodes[i / 6].Restraints & (1 << d)) == 0) reactions[i] = 0;
        }
        foreach (var part in system.Parts.Where(p => p.Element is IGroundElement))
        {
            for (int i = 0; i < part.Dofs.Length; i++)
            for (int j = 0; j < part.Dofs.Length; j++) reactions[part.Dofs[i]] -= part.Stiffness[i, j] * displacement[part.Dofs[j]];
        }
        for (int i = 0; i < reactions.Length; i++) total[i % 6] += reactions[i];
        for (int j = 0; j < nodes.Length; j++)
        {
            var moment = nodes[j].Position.Cross(new(reactions[6 * j], reactions[6 * j + 1], reactions[6 * j + 2]));
            for (int i = 0; i < 3; i++) total[3 + i] += moment[i];
        }
        if (!total.All(double.IsFinite) || !(residual <= 1e-8 * Math.Max(1, scale)))
        {
            throw new ArithmeticException($"Static equilibrium failed {residual}.");
        }
        return new(displacement, reactions, total, residual);
    }
}
